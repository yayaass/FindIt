using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;

namespace FindIt.Business.Notifications
{
    // NotificationService (M2): implements INotificationService. Sends nothing.
    public class NotificationService : INotificationService
    {
        private readonly FindItDbContext _context;
        private readonly TimeProvider _clock;

        public NotificationService(FindItDbContext context, TimeProvider clock)
        {
            _context = context;
            _clock = clock;
        }

        public void Queue(int claimId, ClaimStatus decision, string recipient)
        {
            if (decision == ClaimStatus.Pending)
            {
                throw new ArgumentException("Only a decided claim creates a ClaimDecided event.", nameof(decision));
            }

            // Tracked only. The caller's single SaveChanges writes it together with the decision (ADR-006).
            _context.OutboxEvents.Add(new OutboxEvent
            {
                MessageId = Guid.NewGuid(),
                Type = OutboxEventType.ClaimDecided,
                ClaimId = claimId,
                Recipient = recipient,
                Status = OutboxStatus.Pending,
                Attempts = 0,
                NextAttemptAt = _clock.GetUtcNow().UtcDateTime
            });
        }
    }
}
