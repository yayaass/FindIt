using FindIt.Business.Common;
using FindIt.Business.Reports;
using FindIt.Persistence.Entities;

namespace FindIt.Business.Claims
{
    // ClaimService (M2): the claim workflow - submit, queue, approve or reject, mark Returned.
    public interface IClaimService
    {
        // FR6 (IF3)
        Task<ServiceResult<int>> SubmitAsync(int itemId, string proofDescription, Actor actor);

        // FR7: the queue of pending claims (security)
        Task<ServiceResult<List<ClaimQueueRow>>> GetPendingQueueAsync(Actor actor);

        // FR7: one claim next to the item's private details (security)
        Task<ServiceResult<ClaimReviewView>> GetForReviewAsync(int claimId, Actor actor);

        // FR7 (IF4): approve or reject with a reason, in one transaction (ADR-006)
        Task<ServiceResult> DecideAsync(int claimId, ClaimDecision decision, string reason, Actor actor);

        // FR8 (IF5): mark the item Returned, in one transaction (ADR-006)
        Task<ServiceResult> MarkReturnedAsync(int itemId, Actor actor);

        // FR12: a student sees only his own claims
        Task<List<MyClaimRow>> GetMyClaimsAsync(string userId);

        Task<MyClaimForItem?> GetMyLatestClaimForItemAsync(int itemId, string userId);

        Task<ServiceResult<List<ClaimSummary>>> GetClaimsForItemAsync(int itemId, Actor actor);

        Task<int> CountPendingAsync();
    }

    public enum ClaimDecision
    {
        Approve,
        Reject
    }

    public record ClaimQueueRow(
        int ClaimId,
        int ItemId,
        string CategoryName,
        string ItemDescription,
        string Location,
        string? PhotoFileName,
        string ClaimantName,
        DateTime CreatedAt,
        bool HasPrivateDetails,
        int PendingOnSameItem);

    public record ClaimSummary(int ClaimId, string ClaimantName, ClaimStatus Status, DateTime CreatedAt, string? DecisionReason);

    public record ClaimReviewView(
        int ClaimId,
        ClaimStatus Status,
        string ProofDescription,
        string ClaimantName,
        string ClaimantEmail,
        DateTime CreatedAt,
        string? DecisionReason,
        string? DecidedByName,
        DateTime? DecidedAt,
        ItemPrivateView Item,
        List<ClaimSummary> OtherClaims);

    public record MyClaimRow(
        int ClaimId,
        int ItemId,
        string CategoryName,
        string ItemDescription,
        string Location,
        string? PhotoFileName,
        ClaimStatus Status,
        string ProofDescription,
        string? DecisionReason,
        DateTime CreatedAt,
        DateTime? DecidedAt,
        ItemStatus ItemStatus);

    public record MyClaimForItem(int ClaimId, ClaimStatus Status, string? DecisionReason, DateTime CreatedAt);
}
