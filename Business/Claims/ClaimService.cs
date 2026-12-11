using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Business.Reports;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Claims
{
    public class ClaimService : IClaimService
    {
        private const int MinProofLength = 10;
        private const int MaxTextLength = 1000;

        private readonly FindItDbContext _context;
        private readonly IReportService _reportService;
        private readonly IAuditLogService _auditLog;
        private readonly INotificationService _notificationService;
        private readonly TimeProvider _clock;

        public ClaimService(
            FindItDbContext context,
            IReportService reportService,
            IAuditLogService auditLog,
            INotificationService notificationService,
            TimeProvider clock)
        {
            _context = context;
            _reportService = reportService;
            _auditLog = auditLog;
            _notificationService = notificationService;
            _clock = clock;
        }

        public async Task<ServiceResult<int>> SubmitAsync(int itemId, string proofDescription, Actor actor)
        {
            if (actor.IsStudent == false)
            {
                await _auditLog.RecordDeniedAsync(actor.UserId, $"ClaimService.Submit refused for role {actor.Role} (item {itemId}).");
                return ServiceResult<int>.Fail(ResultStatus.Forbidden, "Only students can submit claims.");
            }

            if (string.IsNullOrWhiteSpace(proofDescription) || proofDescription.Trim().Length < MinProofLength)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid,
                    $"Please describe the contents or marks that prove the item is yours (at least {MinProofLength} characters).");
            }

            if (proofDescription.Length > MaxTextLength)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, $"The description can have at most {MaxTextLength} characters.");
            }

            Item? item = await _context.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId);

            if (item == null)
            {
                return ServiceResult<int>.Fail(ResultStatus.NotFound, "Item not found.");
            }

            if (item.Type != ItemType.Found)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "Claims can be submitted only for found items.");
            }

            if (item.ReportedById == actor.UserId)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "You reported this item yourself, so you cannot claim it.");
            }

            if (item.Status == ItemStatus.Returned)
            {
                return ServiceResult<int>.Fail(ResultStatus.Conflict, "This item was already returned to its owner.");
            }

            if (item.Status == ItemStatus.ClaimApproved)
            {
                return ServiceResult<int>.Fail(ResultStatus.Conflict, "A claim for this item was already approved.");
            }

            bool alreadyPending = await _context.Claims.AnyAsync(c =>
                c.ItemId == itemId && c.ClaimantId == actor.UserId && c.Status == ClaimStatus.Pending);

            if (alreadyPending)
            {
                return ServiceResult<int>.Fail(ResultStatus.Conflict, "You already have a pending claim for this item.");
            }

            Claim claim = new Claim
            {
                ItemId = itemId,
                ClaimantId = actor.UserId,
                ProofDescription = proofDescription.Trim(),
                Status = ClaimStatus.Pending,
                CreatedAt = Now()
            };

            _context.Claims.Add(claim);
            await _context.SaveChangesAsync();

            _auditLog.Record(AuditEntryType.ClaimSubmitted, actor.UserId, "Claim submitted.", claim.Id, itemId);
            await _context.SaveChangesAsync();

            return ServiceResult<int>.Success(claim.Id);
        }

        public async Task<ServiceResult<List<ClaimQueueRow>>> GetPendingQueueAsync(Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                return ServiceResult<List<ClaimQueueRow>>.Fail(ResultStatus.Forbidden, "Security staff only.");
            }

            var pending = await _context.Claims
                .AsNoTracking()
                .Where(c => c.Status == ClaimStatus.Pending)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new
                {
                    c.Id,
                    c.ItemId,
                    CategoryName = c.Item.Category.Name,
                    c.Item.Description,
                    c.Item.Location,
                    c.Item.PhotoFileName,
                    ClaimantName = c.Claimant.DisplayName,
                    c.CreatedAt,
                    PendingOnSameItem = c.Item.Claims.Count(o => o.Status == ClaimStatus.Pending)
                })
                .ToListAsync();

            // Whether private details exist is asked from their owner, ReportService (ADR-005 rule 1).
            HashSet<int> withDetails = await _reportService.GetItemsWithPrivateDetailsAsync(pending.Select(p => p.ItemId));

            List<ClaimQueueRow> rows = pending
                .Select(p => new ClaimQueueRow(
                    p.Id, p.ItemId, p.CategoryName, p.Description, p.Location, p.PhotoFileName,
                    p.ClaimantName, p.CreatedAt, withDetails.Contains(p.ItemId), p.PendingOnSameItem))
                .ToList();

            return ServiceResult<List<ClaimQueueRow>>.Success(rows);
        }

        public async Task<ServiceResult<ClaimReviewView>> GetForReviewAsync(int claimId, Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                return ServiceResult<ClaimReviewView>.Fail(ResultStatus.Forbidden, "Security staff only.");
            }

            var claim = await _context.Claims
                .AsNoTracking()
                .Where(c => c.Id == claimId)
                .Select(c => new
                {
                    c.Id,
                    c.ItemId,
                    c.Status,
                    c.ProofDescription,
                    ClaimantName = c.Claimant.DisplayName,
                    ClaimantEmail = c.Claimant.Email,
                    c.CreatedAt,
                    c.DecisionReason,
                    DecidedByName = c.DecidedBy != null ? c.DecidedBy.DisplayName : null,
                    c.DecidedAt
                })
                .FirstOrDefaultAsync();

            if (claim == null)
            {
                return ServiceResult<ClaimReviewView>.Fail(ResultStatus.NotFound, "Claim not found.");
            }

            // The private view comes from its owner, ReportService (ADR-005 rule 1).
            ServiceResult<ItemPrivateView> item = await _reportService.GetPrivateViewAsync(claim.ItemId, actor);

            if (item.Succeeded == false || item.Value == null)
            {
                return ServiceResult<ClaimReviewView>.Fail(item.Status, item.Message ?? "Item not found.");
            }

            List<ClaimSummary> others = await _context.Claims
                .AsNoTracking()
                .Where(c => c.ItemId == claim.ItemId && c.Id != claim.Id)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ClaimSummary(c.Id, c.Claimant.DisplayName, c.Status, c.CreatedAt, c.DecisionReason))
                .ToListAsync();

            return ServiceResult<ClaimReviewView>.Success(new ClaimReviewView(
                claim.Id, claim.Status, claim.ProofDescription, claim.ClaimantName, claim.ClaimantEmail ?? "",
                claim.CreatedAt, claim.DecisionReason, claim.DecidedByName, claim.DecidedAt, item.Value, others));
        }

        // Flow A of M2 (Figure 3.2). Every change below is only tracked until the single
        // SaveChanges at the end, which writes all of it in one database transaction (ADR-006).
        public async Task<ServiceResult> DecideAsync(int claimId, ClaimDecision decision, string reason, Actor actor)
        {
            // Step 2: second role check inside the service (ADR-002)
            if (actor.IsSecurity == false)
            {
                await _auditLog.RecordDeniedAsync(actor.UserId, $"ClaimService.Decide refused for role {actor.Role} (claim {claimId}).");
                return ServiceResult.Forbidden("Only security staff can decide claims.");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                return ServiceResult.Invalid("Please write the reason for your decision.");
            }

            if (reason.Length > MaxTextLength)
            {
                return ServiceResult.Invalid($"The reason can have at most {MaxTextLength} characters.");
            }

            // Step 3: load the claim and the item, check the state rule
            Claim? claim = await _context.Claims
                .Include(c => c.Item)
                .Include(c => c.Claimant)
                .FirstOrDefaultAsync(c => c.Id == claimId);

            if (claim == null)
            {
                return ServiceResult.NotFound("Claim not found.");
            }

            if (claim.Status != ClaimStatus.Pending)
            {
                return ServiceResult.Conflict($"This claim was already {claim.Status.ToString().ToLowerInvariant()}.");
            }

            bool approve = decision == ClaimDecision.Approve;

            if (approve && claim.Item.Status != ItemStatus.Open)
            {
                return ServiceResult.Conflict("Another claim for this item was already approved, or the item was returned.");
            }

            DateTime now = Now();
            string cleanReason = reason.Trim();

            // Step 4: change the claim
            claim.Status = approve ? ClaimStatus.Approved : ClaimStatus.Rejected;
            claim.DecisionReason = cleanReason;
            claim.DecidedById = actor.UserId;
            claim.DecidedAt = now;

            // Step 5: the item status changes through its owner, ReportService
            if (approve)
            {
                _reportService.SetStatus(claim.Item, ItemStatus.ClaimApproved);
            }

            // Step 6: history entry
            _auditLog.Record(AuditEntryType.ClaimDecided, actor.UserId,
                $"{claim.Status}: {cleanReason}", claim.Id, claim.ItemId);

            // Step 7: ClaimDecided event in the outbox (no email is sent here, ADR-004)
            _notificationService.Queue(claim.Id, claim.Status, claim.Claimant.Email ?? "");

            // Design change (ADR-007): approving one claim closes the other pending claims of the same
            // item in the same transaction, so an item never has an approved claim and open rivals.
            if (approve)
            {
                List<Claim> rivals = await _context.Claims
                    .Include(c => c.Claimant)
                    .Where(c => c.ItemId == claim.ItemId && c.Id != claim.Id && c.Status == ClaimStatus.Pending)
                    .ToListAsync();

                foreach (Claim rival in rivals)
                {
                    rival.Status = ClaimStatus.Rejected;
                    rival.DecisionReason = "Another claim for this item was approved after verification.";
                    rival.DecidedById = actor.UserId;
                    rival.DecidedAt = now;

                    _auditLog.Record(AuditEntryType.ClaimDecided, actor.UserId,
                        $"Rejected automatically: claim #{claim.Id} was approved for the same item.", rival.Id, rival.ItemId);
                    _notificationService.Queue(rival.Id, ClaimStatus.Rejected, rival.Claimant.Email ?? "");
                }
            }

            // Step 8: ONE SaveChanges = one database transaction for claim, item, history and outbox.
            await _context.SaveChangesAsync();

            return ServiceResult.Ok(approve
                ? "Claim approved. The student will be emailed and the item is waiting for handover."
                : "Claim rejected. The student will be emailed with your reason.");
        }

        public async Task<ServiceResult> MarkReturnedAsync(int itemId, Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                await _auditLog.RecordDeniedAsync(actor.UserId, $"ClaimService.MarkReturned refused for role {actor.Role} (item {itemId}).");
                return ServiceResult.Forbidden("Only security staff can mark items as returned.");
            }

            Item? item = await _context.Items.FirstOrDefaultAsync(i => i.Id == itemId);

            if (item == null)
            {
                return ServiceResult.NotFound("Item not found.");
            }

            if (item.Status == ItemStatus.Returned)
            {
                return ServiceResult.Conflict("This item is already marked as returned.");
            }

            // B3: only an item with an approved claim can be handed over
            Claim? approvedClaim = await _context.Claims
                .Where(c => c.ItemId == itemId && c.Status == ClaimStatus.Approved)
                .OrderByDescending(c => c.DecidedAt)
                .FirstOrDefaultAsync();

            if (item.Status != ItemStatus.ClaimApproved || approvedClaim == null)
            {
                return ServiceResult.Conflict("The item has no approved claim yet, so it cannot be handed over.");
            }

            _reportService.SetStatus(item, ItemStatus.Returned);
            _auditLog.Record(AuditEntryType.ItemReturned, actor.UserId,
                $"Item handed over to the claimant of claim #{approvedClaim.Id} after an ID check.", approvedClaim.Id, item.Id);

            // One SaveChanges: item status and history entry together (ADR-006)
            await _context.SaveChangesAsync();

            return ServiceResult.Ok("Item marked as returned. The case is closed.");
        }

        public Task<List<MyClaimRow>> GetMyClaimsAsync(string userId)
        {
            return _context.Claims
                .AsNoTracking()
                .Where(c => c.ClaimantId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new MyClaimRow(
                    c.Id,
                    c.ItemId,
                    c.Item.Category.Name,
                    c.Item.Description,
                    c.Item.Location,
                    c.Item.PhotoFileName,
                    c.Status,
                    c.ProofDescription,
                    c.DecisionReason,
                    c.CreatedAt,
                    c.DecidedAt,
                    c.Item.Status))
                .ToListAsync();
        }

        public Task<MyClaimForItem?> GetMyLatestClaimForItemAsync(int itemId, string userId)
        {
            return _context.Claims
                .AsNoTracking()
                .Where(c => c.ItemId == itemId && c.ClaimantId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new MyClaimForItem(c.Id, c.Status, c.DecisionReason, c.CreatedAt))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult<List<ClaimSummary>>> GetClaimsForItemAsync(int itemId, Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                return ServiceResult<List<ClaimSummary>>.Fail(ResultStatus.Forbidden, "Security staff only.");
            }

            List<ClaimSummary> claims = await _context.Claims
                .AsNoTracking()
                .Where(c => c.ItemId == itemId)
                .OrderByDescending(c => c.CreatedAt)
                .Select(c => new ClaimSummary(c.Id, c.Claimant.DisplayName, c.Status, c.CreatedAt, c.DecisionReason))
                .ToListAsync();

            return ServiceResult<List<ClaimSummary>>.Success(claims);
        }

        public Task<int> CountPendingAsync()
        {
            return _context.Claims.CountAsync(c => c.Status == ClaimStatus.Pending);
        }

        private DateTime Now() => _clock.GetUtcNow().UtcDateTime;
    }
}
