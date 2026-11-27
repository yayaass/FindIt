using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;

namespace FindIt.Business.Reports
{
    public class ReportService : IReportService
    {
        private readonly FindItDbContext _context;

        public ReportService(FindItDbContext context)
        {
            _context = context;
        }

        public void SetStatus(Item item, ItemStatus newStatus)
        {
            item.Status = newStatus;
        }
    }
}