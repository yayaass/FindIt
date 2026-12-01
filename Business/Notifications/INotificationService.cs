using FindIt.Persistence.Entities;

namespace FindIt.Business.Notifications
{
    // INotificationService (M2 Section 4). Adds one Pending event to the outbox inside the same
    // database transaction as the caller. Makes no network call (ADR-004).
    public interface INotificationService
    {
        void Queue(int claimId, ClaimStatus decision, string recipient);
    }
}
