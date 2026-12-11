using FindIt.Business.Common;
using FindIt.Persistence.Entities;

namespace FindIt.Business.Search
{
    // SearchService (M2): search and filter on public fields only, with pagination (FR4, QAS2, QAS3, ASR4).
    public interface ISearchService
    {
        Task<ServiceResult<PagedResult<ItemCard>>> SearchAsync(SearchQuery query);
    }

    public record SearchQuery(
        string? Keyword = null,
        int? CategoryId = null,
        string? Location = null,
        DateTime? From = null,
        DateTime? To = null,
        ItemType? Type = null,
        bool IncludeReturned = false,
        int Page = 1,
        int PageSize = 12)
    {
        public const int DefaultPageSize = 12;
        public const int MaxPageSize = 50;
    }
}
