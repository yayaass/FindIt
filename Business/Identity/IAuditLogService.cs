using FindIt.Persistence.Entities;

namespace FindIt.Business.Identity
{
    // AuditLogService (M2): security log (denied requests) and decision history (who, what, when, reason).
    public interface IAuditLogService
    {
        // Adds an entry to the current unit of work. The caller's SaveChanges saves it
        // in the same transaction (ADR-006).
        void Record(AuditEntryType type, string? actorId, string detail, int? claimId = null, int? itemId = null);

        // Saves a denied request at once (QAS1).
        Task RecordDeniedAsync(string? actorId, string detail);

        Task<List<AuditLogEntryView>> GetRecentAsync(int count, AuditEntryType? type = null);

        Task<int> CountAsync(AuditEntryType type, DateTime? since = null);
    }

    public record AuditLogEntryView(
        int Id,
        AuditEntryType Type,
        string ActorName,
        string Detail,
        int? ClaimId,
        int? ItemId,
        DateTime CreatedAt);
}
