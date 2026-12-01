using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FindIt.Business.Notifications
{
    public class OutboxMonitor : IOutboxMonitor
    {
        private readonly FindItDbContext _context;
        private readonly EmailOutageSwitch _outage;
        private readonly NotificationOptions _options;
        private readonly TimeProvider _clock;

        public OutboxMonitor(FindItDbContext context, EmailOutageSwitch outage, IOptions<NotificationOptions> options, TimeProvider clock)
        {
            _context = context;
            _outage = outage;
            _options = options.Value;
            _clock = clock;
        }

        public bool OutageSimulationAllowed => _options.AllowOutageSimulation;

        public bool OutageSimulated => _outage.IsOn;

        public string EmailMode => _options.Mode;

        public async Task<OutboxStats> GetStatsAsync()
        {
            var counts = await _context.OutboxEvents
                .AsNoTracking()
                .GroupBy(e => e.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            DateTime? oldestPending = await _context.OutboxEvents
                .Where(e => e.Status == OutboxStatus.Pending)
                .OrderBy(e => e.Id)
                .Select(e => (DateTime?)e.NextAttemptAt)
                .FirstOrDefaultAsync();

            int CountOf(OutboxStatus status) => counts.Where(c => c.Status == status).Sum(c => c.Count);

            return new OutboxStats(CountOf(OutboxStatus.Pending), CountOf(OutboxStatus.Sent), CountOf(OutboxStatus.Failed), oldestPending);
        }

        public Task<List<OutboxEventRow>> GetRecentAsync(int count)
        {
            return _context.OutboxEvents
                .AsNoTracking()
                .OrderByDescending(e => e.Id)
                .Take(count)
                .Select(e => new OutboxEventRow(
                    e.Id, e.MessageId, e.ClaimId, e.Recipient, e.Status, e.Attempts, e.NextAttemptAt, e.SentAt))
                .ToListAsync();
        }

        public void SetOutage(bool isOn)
        {
            if (_options.AllowOutageSimulation)
            {
                _outage.Set(isOn);
            }
        }

        public async Task<int> RetryNowAsync()
        {
            DateTime now = _clock.GetUtcNow().UtcDateTime;
            List<OutboxEvent> pending = await _context.OutboxEvents.Where(e => e.Status == OutboxStatus.Pending).ToListAsync();

            foreach (OutboxEvent e in pending)
            {
                e.NextAttemptAt = now;
            }

            await _context.SaveChangesAsync();
            return pending.Count;
        }
    }
}
