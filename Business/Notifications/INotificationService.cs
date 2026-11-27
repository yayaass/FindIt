using FindIt.Persistence.Entities;

namespace FindIt.Business.Notifications
{
    public interface INotificationService
    {
        void Queue(int claimId, ClaimStatus decision, string recipient);
    }
}