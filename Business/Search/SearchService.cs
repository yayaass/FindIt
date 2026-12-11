using FindIt.Business.Common;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Search
{
    public class SearchService : ISearchService
    {
        private readonly FindItDbContext _context;

        public SearchService(FindItDbContext context)
        {
            _context = context;
        }

        public async Task<ServiceResult<PagedResult<ItemCard>>> SearchAsync(SearchQuery query)
        {
            if (query.From != null && query.To != null && query.From.Value.Date > query.To.Value.Date)
            {
                return ServiceResult<PagedResult<ItemCard>>.Fail(ResultStatus.Invalid, "The 'from' date must be before the 'to' date.");
            }

            int pageSize = Math.Clamp(query.PageSize, 1, SearchQuery.MaxPageSize);
            int page = Math.Max(1, query.Page);

            // Reads Item and Category only. ItemPrivateDetails is never joined, so private text
            // can never produce a match (ADR-005 rule 4, QAS2).
            IQueryable<Item> items = _context.Items.AsNoTracking();

            if (query.IncludeReturned == false)
            {
                items = items.Where(i => i.Status != ItemStatus.Returned);
            }

            if (query.Type != null)
            {
                items = items.Where(i => i.Type == query.Type.Value);
            }

            // Indexed columns first (CategoryId, EventDate, Location): indexes tactic, ASR4.
            if (query.CategoryId != null)
            {
                items = items.Where(i => i.CategoryId == query.CategoryId.Value);
            }

            if (query.From != null)
            {
                DateTime from = query.From.Value.Date;
                items = items.Where(i => i.EventDate >= from);
            }

            if (query.To != null)
            {
                DateTime toExclusive = query.To.Value.Date.AddDays(1);
                items = items.Where(i => i.EventDate < toExclusive);
            }

            if (string.IsNullOrWhiteSpace(query.Location) == false)
            {
                string location = query.Location.Trim();
                items = items.Where(i => i.Location.Contains(location));
            }

            if (string.IsNullOrWhiteSpace(query.Keyword) == false)
            {
                foreach (string word in query.Keyword.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5))
                {
                    string w = word;
                    items = items.Where(i =>
                        i.Description.Contains(w) ||
                        i.Location.Contains(w) ||
                        i.Category.Name.Contains(w));
                }
            }

            int total = await items.CountAsync();

            List<ItemCard> pageItems = await items
                .OrderByDescending(i => i.EventDate)
                .ThenByDescending(i => i.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new ItemCard(
                    i.Id,
                    i.Type,
                    i.Category.Name,
                    i.Description,
                    i.Location,
                    i.EventDate,
                    i.Status,
                    i.PhotoFileName,
                    i.CreatedAt))
                .ToListAsync();

            return ServiceResult<PagedResult<ItemCard>>.Success(new PagedResult<ItemCard>(pageItems, page, pageSize, total));
        }
    }
}
