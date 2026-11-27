using FindIt.Persistence.Entities;

namespace FindIt.Business.Reports
{
    public interface IReportService
    {
        void SetStatus(Item item, ItemStatus newStatus);
    }
}