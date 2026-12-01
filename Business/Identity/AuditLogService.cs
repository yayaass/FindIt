using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Identity
{
    public class AuditLogService : IAuditLogService
    {
        private const int MaxDetailLength = 1000;

        private readonly FindItDbContext _context;
        private readonly TimeProvider _clock;

        public AuditLogService(FindItDbContext context, TimeProvider clock)
        {
            _context = context;
            _clock = clock;
        }

        public void Record(AuditEntryType type, string? actorId, string detail, int? claimId = null, int? itemId = null)
        {
            _context.AuditLogEntries.Add(new AuditLogEntry
            {
                EntryType = type,
                ActorId = actorId,
                Detail = Trim(detail),
                ClaimId = claimId,
                ItemId = itemId,
                CreatedAt = _clock.GetUtcNow().UtcDateTime
            });
        }

        public async Task RecordDeniedAsync(string? actorId, string detail)
        {
            Record(AuditEntryType.AccessDenied, actorId, detail);
            await _context.SaveChangesAsync();
        }

        public async Task<List<AuditLogEntryView>> GetRecentAsync(int count, AuditEntryType? type = null)
        {
            IQueryable<AuditLogEntry> query = _context.AuditLogEntries.AsNoTracking();

            if (type != null)
            {
                query = query.Where(a => a.EntryType == type.Value);
            }

            return await query
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Take(count)
                .Select(a => new AuditLogEntryView(
                    a.Id,
                    a.EntryType,
                    a.Actor != null ? a.Actor.DisplayName : "System",
                    a.Detail,
                    a.ClaimId,
                    a.ItemId,
                    a.CreatedAt))
                .ToListAsync();
        }

        public async Task<int> CountAsync(AuditEntryType type, DateTime? since = null)
        {
            IQueryable<AuditLogEntry> query = _context.AuditLogEntries.Where(a => a.EntryType == type);

            if (since != null)
            {
                query = query.Where(a => a.CreatedAt >= since.Value);
            }

            return await query.CountAsync();
        }

        private static string Trim(string detail)
        {
            if (string.IsNullOrEmpty(detail))
            {
                return "-";
            }

            return detail.Length <= MaxDetailLength ? detail : detail[..MaxDetailLength];
        }
    }
}
