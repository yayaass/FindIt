using FindIt.Business.Categories;
using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using FindIt.Persistence.Storage;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Reports
{
    public class ReportService : IReportService
    {
        private const int MaxTextLength = 1000;
        private const int MaxLocationLength = 200;

        private readonly FindItDbContext _context;
        private readonly IPhotoStorage _photoStorage;
        private readonly ICategoryService _categoryService;
        private readonly IAuditLogService _auditLog;
        private readonly TimeProvider _clock;

        public ReportService(
            FindItDbContext context,
            IPhotoStorage photoStorage,
            ICategoryService categoryService,
            IAuditLogService auditLog,
            TimeProvider clock)
        {
            _context = context;
            _photoStorage = photoStorage;
            _categoryService = categoryService;
            _auditLog = auditLog;
            _clock = clock;
        }

        public async Task<ServiceResult<int>> CreateAsync(CreateReportInput input, Actor actor)
        {
            // 1. Validate everything before anything is saved (IF1: 400 and 413)
            if (string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length < 3)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "Please describe the item (at least 3 characters).");
            }

            if (input.Description.Length > MaxTextLength)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, $"The description can have at most {MaxTextLength} characters.");
            }

            if (string.IsNullOrWhiteSpace(input.Location) || input.Location.Length > MaxLocationLength)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "Please say where the item was lost or found.");
            }

            DateTime today = _clock.GetUtcNow().UtcDateTime.Date;

            if (input.EventDate.Date > today.AddDays(1))
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "The date cannot be in the future.");
            }

            if (await _categoryService.IsActiveAsync(input.CategoryId) == false)
            {
                return ServiceResult<int>.Fail(ResultStatus.Invalid, "Please choose a category from the list.");
            }

            if (input.Photo != null)
            {
                PhotoCheck check = _photoStorage.Check(input.Photo);

                if (check.Result == PhotoCheckResult.TooLarge)
                {
                    return ServiceResult<int>.Fail(ResultStatus.PayloadTooLarge, check.Message!);
                }

                if (check.IsOk == false)
                {
                    return ServiceResult<int>.Fail(ResultStatus.Invalid, check.Message!);
                }
            }

            // 2. Save the report. If the photo cannot be saved, the report is not created (IF1).
            Item item = new Item
            {
                Type = input.Type,
                CategoryId = input.CategoryId,
                Description = input.Description.Trim(),
                Location = input.Location.Trim(),
                EventDate = input.EventDate.Date,
                Status = ItemStatus.Open,
                ReportedById = actor.UserId,
                CreatedAt = _clock.GetUtcNow().UtcDateTime
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            string? savedPhoto = null;

            try
            {
                _context.Items.Add(item);
                await _context.SaveChangesAsync();

                if (input.Photo != null)
                {
                    savedPhoto = await _photoStorage.SaveAsync(item.Id, input.Photo);
                    item.PhotoFileName = savedPhoto;
                }

                _auditLog.Record(AuditEntryType.ReportCreated, actor.UserId, $"{item.Type} report created.", itemId: item.Id);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();

                if (savedPhoto != null)
                {
                    _photoStorage.Delete(savedPhoto);
                }

                throw;
            }

            return ServiceResult<int>.Success(item.Id);
        }

        public Task<ItemPublicView?> GetPublicAsync(int itemId, string currentUserId)
        {
            // Selects from Item and Category only. ItemPrivateDetails is never read here (ADR-005 rule 2).
            return _context.Items
                .AsNoTracking()
                .Where(i => i.Id == itemId)
                .Select(i => new ItemPublicView(
                    i.Id,
                    i.Type,
                    i.CategoryId,
                    i.Category.Name,
                    i.Description,
                    i.Location,
                    i.EventDate,
                    i.Status,
                    i.PhotoFileName,
                    i.CreatedAt,
                    i.ReportedById == currentUserId))
                .FirstOrDefaultAsync();
        }

        public async Task<ServiceResult<ItemPrivateView>> GetPrivateViewAsync(int itemId, Actor actor)
        {
            // Rule 3 of ADR-005: the private view is built only for security staff.
            if (actor.IsSecurity == false)
            {
                return ServiceResult<ItemPrivateView>.Fail(ResultStatus.Forbidden, "Only security staff can see private details.");
            }

            var row = await _context.Items
                .AsNoTracking()
                .Where(i => i.Id == itemId)
                .Select(i => new
                {
                    Public = new ItemPublicView(
                        i.Id, i.Type, i.CategoryId, i.Category.Name, i.Description, i.Location,
                        i.EventDate, i.Status, i.PhotoFileName, i.CreatedAt, i.ReportedById == actor.UserId),
                    ReporterName = i.ReportedBy.DisplayName,
                    ReporterEmail = i.ReportedBy.Email,
                    Private = i.PrivateDetails == null
                        ? null
                        : new PrivateDetailsView(
                            i.PrivateDetails.Contents,
                            i.PrivateDetails.DistinguishingMarks,
                            i.PrivateDetails.RecordedBy.DisplayName,
                            i.PrivateDetails.RecordedAt)
                })
                .FirstOrDefaultAsync();

            if (row == null)
            {
                return ServiceResult<ItemPrivateView>.Fail(ResultStatus.NotFound, "Item not found.");
            }

            return ServiceResult<ItemPrivateView>.Success(
                new ItemPrivateView(row.Public, row.ReporterName, row.ReporterEmail ?? "", row.Private));
        }

        public async Task<ServiceResult> RecordPrivateDetailsAsync(int itemId, string contents, string distinguishingMarks, Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                return ServiceResult.Forbidden("Only security staff can record private details.");
            }

            if (string.IsNullOrWhiteSpace(contents) || string.IsNullOrWhiteSpace(distinguishingMarks))
            {
                return ServiceResult.Invalid("Please fill in both the contents and the distinguishing marks.");
            }

            if (contents.Length > MaxTextLength || distinguishingMarks.Length > MaxTextLength)
            {
                return ServiceResult.Invalid($"Each field can have at most {MaxTextLength} characters.");
            }

            Item? item = await _context.Items
                .Include(i => i.PrivateDetails)
                .FirstOrDefaultAsync(i => i.Id == itemId);

            if (item == null)
            {
                return ServiceResult.NotFound("Item not found.");
            }

            if (item.Type != ItemType.Found)
            {
                return ServiceResult.Invalid("Private details are recorded only for found items.");
            }

            DateTime now = _clock.GetUtcNow().UtcDateTime;

            if (item.PrivateDetails == null)
            {
                item.PrivateDetails = new ItemPrivateDetails { ItemId = item.Id };
            }

            item.PrivateDetails.Contents = contents.Trim();
            item.PrivateDetails.DistinguishingMarks = distinguishingMarks.Trim();
            item.PrivateDetails.RecordedById = actor.UserId;
            item.PrivateDetails.RecordedAt = now;

            // The log says that details were recorded, never what they are (ASR2).
            _auditLog.Record(AuditEntryType.PrivateDetailsRecorded, actor.UserId, "Private details recorded.", itemId: item.Id);
            await _context.SaveChangesAsync();

            return ServiceResult.Ok("Private details saved. Only security staff can see them.");
        }

        public Task<List<ItemCard>> GetMyReportsAsync(string userId)
        {
            return _context.Items
                .AsNoTracking()
                .Where(i => i.ReportedById == userId)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new ItemCard(i.Id, i.Type, i.Category.Name, i.Description, i.Location,
                    i.EventDate, i.Status, i.PhotoFileName, i.CreatedAt))
                .ToListAsync();
        }

        public Task<List<ItemCard>> GetRecentAsync(int count, ItemType? type = null)
        {
            IQueryable<Item> query = _context.Items.AsNoTracking().Where(i => i.Status == ItemStatus.Open);

            if (type != null)
            {
                query = query.Where(i => i.Type == type.Value);
            }

            return query
                .OrderByDescending(i => i.CreatedAt)
                .ThenByDescending(i => i.Id)
                .Take(count)
                .Select(i => new ItemCard(i.Id, i.Type, i.Category.Name, i.Description, i.Location,
                    i.EventDate, i.Status, i.PhotoFileName, i.CreatedAt))
                .ToListAsync();
        }

        public async Task<ServiceResult<List<SecurityItemRow>>> GetFoundItemsAsync(SecurityItemFilter filter, Actor actor)
        {
            if (actor.IsSecurity == false)
            {
                return ServiceResult<List<SecurityItemRow>>.Fail(ResultStatus.Forbidden, "Security staff only.");
            }

            IQueryable<Item> query = _context.Items.AsNoTracking().Where(i => i.Type == ItemType.Found);

            query = filter switch
            {
                SecurityItemFilter.NeedsDetails => query.Where(i => i.PrivateDetails == null && i.Status != ItemStatus.Returned),
                SecurityItemFilter.AwaitingReturn => query.Where(i => i.Status == ItemStatus.ClaimApproved),
                _ => query
            };

            List<SecurityItemRow> rows = await query
                .OrderByDescending(i => i.CreatedAt)
                .Take(200)
                .Select(i => new SecurityItemRow(
                    i.Id,
                    i.Category.Name,
                    i.Description,
                    i.Location,
                    i.EventDate,
                    i.Status,
                    i.PhotoFileName,
                    i.PrivateDetails != null,
                    i.Claims.Count(c => c.Status == ClaimStatus.Pending)))
                .ToListAsync();

            return ServiceResult<List<SecurityItemRow>>.Success(rows);
        }

        public async Task<ReportStats> GetStatsAsync()
        {
            var counts = await _context.Items
                .AsNoTracking()
                .GroupBy(i => new { i.Type, i.Status })
                .Select(g => new { g.Key.Type, g.Key.Status, Count = g.Count() })
                .ToListAsync();

            int CountOf(ItemType? type, ItemStatus status) =>
                counts.Where(c => (type == null || c.Type == type) && c.Status == status).Sum(c => c.Count);

            int foundWithoutDetails = await _context.Items.CountAsync(i =>
                i.Type == ItemType.Found && i.PrivateDetails == null && i.Status != ItemStatus.Returned);

            return new ReportStats(
                OpenLost: CountOf(ItemType.Lost, ItemStatus.Open),
                OpenFound: CountOf(ItemType.Found, ItemStatus.Open),
                AwaitingReturn: CountOf(null, ItemStatus.ClaimApproved),
                Returned: CountOf(null, ItemStatus.Returned),
                FoundWithoutDetails: foundWithoutDetails,
                Total: counts.Sum(c => c.Count));
        }

        public long MaxPhotoBytes => _photoStorage.MaxBytes;

        public async Task<HashSet<int>> GetItemsWithPrivateDetailsAsync(IEnumerable<int> itemIds)
        {
            List<int> ids = itemIds.Distinct().ToList();

            List<int> withDetails = await _context.ItemPrivateDetails
                .AsNoTracking()
                .Where(p => ids.Contains(p.ItemId))
                .Select(p => p.ItemId)
                .ToListAsync();

            return withDetails.ToHashSet();
        }

        public async Task<PhotoFile?> OpenPhotoAsync(string fileName)
        {
            Stream? stream = await _photoStorage.OpenAsync(fileName);

            if (stream == null)
            {
                return null;
            }

            string contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "image/jpeg"
            };

            return new PhotoFile(stream, contentType);
        }

        public void SetStatus(Item item, ItemStatus newStatus)
        {
            // The status rules exist in one place (M2 component view).
            bool allowed = (item.Status, newStatus) switch
            {
                (ItemStatus.Open, ItemStatus.ClaimApproved) => true,
                (ItemStatus.ClaimApproved, ItemStatus.Returned) => true,
                _ => item.Status == newStatus
            };

            if (allowed == false)
            {
                throw new InvalidOperationException($"An item cannot move from {item.Status} to {newStatus}.");
            }

            item.Status = newStatus;
        }
    }
}
