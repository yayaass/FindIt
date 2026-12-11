using FindIt.Business.Identity;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FindIt.Business.Notifications
{
    // NotificationWorker (M2, ADR-004, Flow B): a background service inside the web application.
    // It reads Pending outbox events that are due, sends each one through IEmailSender, and marks it
    // Sent or Failed. A temporary failure keeps the event Pending and plans the next attempt.
    public class NotificationWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly NotificationOptions _options;
        private readonly TimeProvider _clock;
        private readonly ILogger<NotificationWorker> _logger;

        public NotificationWorker(
            IServiceScopeFactory scopeFactory,
            IOptions<NotificationOptions> options,
            TimeProvider clock,
            ILogger<NotificationWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options.Value;
            _clock = clock;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_options.WorkerEnabled == false)
            {
                return;
            }

            // Give the application a moment to finish starting (database migration, seed data).
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken).ContinueWith(_ => { });

            while (stoppingToken.IsCancellationRequested == false)
            {
                try
                {
                    await ProcessDueEventsAsync(stoppingToken);
                }
                catch (Exception ex) when (stoppingToken.IsCancellationRequested == false)
                {
                    // The worker must never stop the web application.
                    _logger.LogError(ex, "Outbox processing failed; it will run again.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, _options.PollIntervalSeconds)), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        // One pass over the due events. Public so the tests (QAS5) can run it step by step.
        public async Task<OutboxRunResult> ProcessDueEventsAsync(CancellationToken cancellationToken = default)
        {
            using IServiceScope scope = _scopeFactory.CreateScope();
            FindItDbContext context = scope.ServiceProvider.GetRequiredService<FindItDbContext>();
            IEmailSender sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
            IAuditLogService auditLog = scope.ServiceProvider.GetRequiredService<IAuditLogService>();

            DateTime now = _clock.GetUtcNow().UtcDateTime;

            List<OutboxEvent> dueEvents = await context.OutboxEvents
                .Where(e => e.Status == OutboxStatus.Pending && e.NextAttemptAt <= now)
                .OrderBy(e => e.NextAttemptAt)
                .ThenBy(e => e.Id)
                .Take(Math.Max(1, _options.BatchSize))
                .ToListAsync(cancellationToken);

            OutboxRunResult result = new OutboxRunResult();

            foreach (OutboxEvent outboxEvent in dueEvents)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var claim = await context.Claims
                    .AsNoTracking()
                    .Where(c => c.Id == outboxEvent.ClaimId)
                    .Select(c => new
                    {
                        c.Id,
                        c.Status,
                        c.DecisionReason,
                        ClaimantName = c.Claimant.DisplayName,
                        CategoryName = c.Item.Category.Name,
                        ItemDescription = c.Item.Description
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                EmailSendResult sendResult;

                if (claim == null)
                {
                    sendResult = EmailSendResult.PermanentFailure;
                }
                else
                {
                    var (subject, body) = EmailTemplates.ClaimDecided(
                        claim.ClaimantName, claim.Status, claim.CategoryName, claim.ItemDescription, claim.DecisionReason, claim.Id);

                    try
                    {
                        sendResult = await sender.SendAsync(outboxEvent.MessageId, outboxEvent.Recipient, subject, body);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning("Email sender threw for event {MessageId}: {Message}", outboxEvent.MessageId, ex.Message);
                        sendResult = EmailSendResult.TemporaryFailure;
                    }
                }

                outboxEvent.Attempts++;
                DateTime after = _clock.GetUtcNow().UtcDateTime;

                switch (sendResult)
                {
                    case EmailSendResult.Sent:
                        // Acknowledge after processing: marked Sent only after the provider accepted it.
                        outboxEvent.Status = OutboxStatus.Sent;
                        outboxEvent.SentAt = after;
                        result.Sent++;
                        break;

                    case EmailSendResult.TemporaryFailure when outboxEvent.Attempts < _options.MaxAttempts:
                        outboxEvent.NextAttemptAt = after.Add(RetryDelay(outboxEvent.Attempts));
                        result.Retried++;
                        break;

                    default:
                        outboxEvent.Status = OutboxStatus.Failed;
                        auditLog.Record(AuditEntryType.EmailFailed, null,
                            $"Email for claim #{outboxEvent.ClaimId} to {outboxEvent.Recipient} failed after {outboxEvent.Attempts} attempt(s) ({sendResult}).",
                            claimId: outboxEvent.ClaimId);
                        result.Failed++;
                        break;
                }

                // Saved after every event, so a crash can repeat at most the one email in progress (R4).
                await context.SaveChangesAsync(cancellationToken);
            }

            return result;
        }

        public TimeSpan RetryDelay(int attempts)
        {
            // 15 s, 30 s, 60 s, 120 s, 240 s, then every 300 s (exponential back-off with a cap).
            double seconds = _options.FirstRetryDelaySeconds * Math.Pow(2, Math.Max(0, attempts - 1));
            return TimeSpan.FromSeconds(Math.Min(seconds, _options.MaxRetryDelaySeconds));
        }
    }

    public class OutboxRunResult
    {
        public int Sent { get; set; }

        public int Retried { get; set; }

        public int Failed { get; set; }
    }
}
