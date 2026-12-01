using FindIt.Business.Claims;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FindIt.Tests.Quality
{
    // Task R6 - QAS5 evidence (ADR-004, risks R4 and R7).
    //
    // Method: the fake email sender is switched to "outage". 25 claims are decided. The worker runs
    // repeatedly during the outage. Then the service recovers and the clock moves forward.
    // Checks: 100% of decisions saved, every email delivered after recovery within the QAS5 limit
    // (1 hour), and no message id sent again after a success.
    public class Qas5EmailOutageTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;
        private readonly ManualClock _clock = new ManualClock(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
        private readonly EmailOutageSwitch _outage = new EmailOutageSwitch();
        private readonly FakeEmailSender _sender;
        private readonly NotificationOptions _options = new NotificationOptions { WorkerEnabled = false };
        private readonly ServiceProvider _provider;
        private readonly ITestOutputHelper _output;

        public Qas5EmailOutageTests(ITestOutputHelper output)
        {
            _output = output;
            using (var context = _db.CreateContext())
            {
                _data = TestData.Seed(context);
            }

            _sender = new FakeEmailSender(Options.Create(_options), _outage);

            ServiceCollection services = new ServiceCollection();
            services.AddDbContext<FindItDbContext>(o => o.UseSqlite(_db.Connection));
            services.AddSingleton<TimeProvider>(_clock);
            services.AddScoped<IAuditLogService, AuditLogService>();
            services.AddSingleton<IEmailSender>(_sender);
            _provider = services.BuildServiceProvider();
        }

        public void Dispose()
        {
            _provider.Dispose();
            _db.Dispose();
        }

        private NotificationWorker Worker() => new NotificationWorker(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(_options),
            _clock,
            NullLogger<NotificationWorker>.Instance);

        private async Task<List<int>> DecideClaimsAsync(int count)
        {
            List<int> claimIds = new List<int>();

            for (int i = 0; i < count; i++)
            {
                (int _, int claimId) = SeedClaim(i);
                using var context = _db.CreateContext();
                var result = await new Services(context, _clock).Claims.DecideAsync(
                    claimId, i % 3 == 0 ? ClaimDecision.Reject : ClaimDecision.Approve, "Decided during the outage", _data.OfficerActor);

                // QAS5: the decision never fails because of email
                Assert.True(result.Succeeded, result.Message);
                claimIds.Add(claimId);
            }

            return claimIds;
        }

        private (int, int) SeedClaim(int i)
        {
            using var context = _db.CreateContext();
            return _data.NewPendingClaim(context, 1000 + i);
        }

        [Fact]
        public async Task Decisions_are_saved_during_an_outage_and_emails_arrive_after_recovery()
        {
            const int decisions = 25;
            _outage.Set(true);
            DateTimeOffset outageStart = _clock.Now;

            List<int> claimIds = await DecideClaimsAsync(decisions);
            NotificationWorker worker = Worker();

            // 30 minutes of outage: the worker keeps trying with back-off
            for (int minute = 0; minute < 30; minute++)
            {
                await worker.ProcessDueEventsAsync();
                _clock.Advance(TimeSpan.FromMinutes(1));
            }

            int savedDecisions;
            int pendingDuringOutage;
            using (var context = _db.CreateContext())
            {
                savedDecisions = await context.Claims.CountAsync(c => claimIds.Contains(c.Id) && c.Status != ClaimStatus.Pending);
                pendingDuringOutage = await context.OutboxEvents.CountAsync(o => o.Status == OutboxStatus.Pending);
            }

            Assert.Equal(decisions, savedDecisions);
            Assert.Equal(decisions, pendingDuringOutage);
            Assert.Empty(_sender.Delivered);

            // Recovery
            _outage.Set(false);
            DateTimeOffset recoveredAt = _clock.Now;
            TimeSpan? allDeliveredAfter = null;

            for (int step = 0; step < 120 && allDeliveredAfter == null; step++)
            {
                await worker.ProcessDueEventsAsync();

                using var context = _db.CreateContext();
                if (await context.OutboxEvents.CountAsync(o => o.Status == OutboxStatus.Sent) == decisions)
                {
                    allDeliveredAfter = _clock.Now - recoveredAt;
                }

                _clock.Advance(TimeSpan.FromSeconds(30));
            }

            // Extra passes: nothing may be sent twice
            for (int i = 0; i < 5; i++)
            {
                await worker.ProcessDueEventsAsync();
                _clock.Advance(TimeSpan.FromMinutes(10));
            }

            int distinctMessages = _sender.Delivered.Select(d => d.MessageId).Distinct().Count();

            List<string> report = new List<string>
            {
                "QAS5 email service failure (task R6)",
                $"Decisions made during the outage: {decisions}",
                $"Decisions saved: {savedDecisions} ({100.0 * savedDecisions / decisions:0}%)",
                $"Outage length simulated: {(recoveredAt - outageStart).TotalMinutes:0} minutes, send attempts during outage: {_sender.Attempts}",
                $"Emails delivered after recovery: {_sender.Delivered.Count}/{decisions}",
                $"Time from recovery to last delivery: {allDeliveredAfter?.TotalMinutes:0.0} minutes (target: under 60)",
                $"Distinct message ids delivered: {distinctMessages}",
                $"Repeated sends after success: {_sender.RepeatedAfterSuccess} (target: 0)",
                $"Result: {(savedDecisions == decisions && allDeliveredAfter < TimeSpan.FromHours(1) && _sender.RepeatedAfterSuccess == 0 ? "MET" : "NOT MET")}"
            };
            string path = Evidence.Write("QAS5-email-outage.txt", report);
            report.ForEach(_output.WriteLine);
            _output.WriteLine($"Written to {path}");

            Assert.NotNull(allDeliveredAfter);
            Assert.True(allDeliveredAfter < TimeSpan.FromHours(1));
            Assert.Equal(decisions, _sender.Delivered.Count);
            Assert.Equal(decisions, distinctMessages);
            Assert.Equal(0, _sender.RepeatedAfterSuccess);
        }

        [Fact]
        public async Task A_permanently_rejected_address_is_marked_failed_and_logged()
        {
            await DecideClaimsAsync(1);
            _sender.FailNextCalls = 1;
            _sender.FailureResult = EmailSendResult.PermanentFailure;

            var result = await Worker().ProcessDueEventsAsync();

            Assert.Equal(1, result.Failed);
            using var context = _db.CreateContext();
            Assert.Equal(OutboxStatus.Failed, (await context.OutboxEvents.SingleAsync()).Status);
            Assert.Equal(1, await context.AuditLogEntries.CountAsync(a => a.EntryType == AuditEntryType.EmailFailed));
        }

        [Fact]
        public async Task After_the_attempt_limit_an_event_is_marked_failed()
        {
            await DecideClaimsAsync(1);
            _options.MaxAttempts = 3;
            _outage.Set(true);
            NotificationWorker worker = Worker();

            for (int i = 0; i < 10; i++)
            {
                await worker.ProcessDueEventsAsync();
                _clock.Advance(TimeSpan.FromMinutes(10));
            }

            using var context = _db.CreateContext();
            OutboxEvent e = await context.OutboxEvents.SingleAsync();
            Assert.Equal(OutboxStatus.Failed, e.Status);
            Assert.Equal(3, e.Attempts);
        }

        [Fact]
        public void The_retry_delay_never_exceeds_five_minutes()
        {
            NotificationWorker worker = Worker();
            Assert.Equal(TimeSpan.FromSeconds(15), worker.RetryDelay(1));
            Assert.Equal(TimeSpan.FromSeconds(30), worker.RetryDelay(2));
            Assert.All(Enumerable.Range(1, 30), n => Assert.True(worker.RetryDelay(n) <= TimeSpan.FromMinutes(5)));
        }

        [Fact]
        public async Task The_email_contains_public_fields_only()
        {
            await DecideClaimsAsync(1);
            await Worker().ProcessDueEventsAsync();

            SentEmail email = Assert.Single(_sender.Delivered);
            Assert.DoesNotContain("zebracode", email.Body);
            Assert.Contains("Fault injection item", email.Body);
        }
    }
}
