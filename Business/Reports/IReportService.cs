using FindIt.Business.Common;
using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Http;

namespace FindIt.Business.Reports
{
    // ReportService (M2): creates reports, builds the public view for everyone and the private view
    // for security staff only, and owns the item status (only component that changes it).
    public interface IReportService
    {
        // FR2 (IF1)
        Task<ServiceResult<int>> CreateAsync(CreateReportInput input, Actor actor);

        // FR5: public fields only (ADR-005)
        Task<ItemPublicView?> GetPublicAsync(int itemId, string currentUserId);

        // FR3: private view, security staff only (second check behind the role policy)
        Task<ServiceResult<ItemPrivateView>> GetPrivateViewAsync(int itemId, Actor actor);

        // FR3: security records the private proof of a found item
        Task<ServiceResult> RecordPrivateDetailsAsync(int itemId, string contents, string distinguishingMarks, Actor actor);

        Task<List<ItemCard>> GetMyReportsAsync(string userId);

        Task<List<ItemCard>> GetRecentAsync(int count, ItemType? type = null);

        Task<ServiceResult<List<SecurityItemRow>>> GetFoundItemsAsync(SecurityItemFilter filter, Actor actor);

        Task<ReportStats> GetStatsAsync();

        Task<PhotoFile?> OpenPhotoAsync(string fileName);

        long MaxPhotoBytes { get; }

        // Which of these items have private details? (Only ReportService reads ItemPrivateDetails.)
        Task<HashSet<int>> GetItemsWithPrivateDetailsAsync(IEnumerable<int> itemIds);

        // The only place where an item status changes (called by ClaimService inside its transaction).
        void SetStatus(Item item, ItemStatus newStatus);
    }

    public record CreateReportInput(
        ItemType Type,
        int CategoryId,
        string Description,
        string Location,
        DateTime EventDate,
        IFormFile? Photo);

    public record ItemPublicView(
        int Id,
        ItemType Type,
        int CategoryId,
        string CategoryName,
        string Description,
        string Location,
        DateTime EventDate,
        ItemStatus Status,
        string? PhotoFileName,
        DateTime CreatedAt,
        bool IsMine);

    public record PrivateDetailsView(string Contents, string DistinguishingMarks, string RecordedByName, DateTime RecordedAt);

    public record ItemPrivateView(
        ItemPublicView Item,
        string ReporterName,
        string ReporterEmail,
        PrivateDetailsView? PrivateDetails);

    public enum SecurityItemFilter
    {
        NeedsDetails,
        AwaitingReturn,
        AllFound
    }

    public record SecurityItemRow(
        int Id,
        string CategoryName,
        string Description,
        string Location,
        DateTime EventDate,
        ItemStatus Status,
        string? PhotoFileName,
        bool HasPrivateDetails,
        int PendingClaims);

    public record ReportStats(int OpenLost, int OpenFound, int AwaitingReturn, int Returned, int FoundWithoutDetails, int Total);

    public record PhotoFile(Stream Content, string ContentType);
}
