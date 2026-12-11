using FindIt.Business.Categories;
using FindIt.Business.Common;
using FindIt.Business.Search;
using FindIt.Persistence.Entities;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Search
{
    // SearchController (M2): search page and results (FR4, IF2). Any signed-in user.
    public class SearchController : FindItController
    {
        private readonly ISearchService _searchService;
        private readonly ICategoryService _categoryService;

        public SearchController(ISearchService searchService, ICategoryService categoryService)
        {
            _searchService = searchService;
            _categoryService = categoryService;
        }

        // IF2: GET /items?category=&location=&from=&to=&q=&page=
        [HttpGet("items")]
        public async Task<IActionResult> Index([FromQuery] SearchFormModel form)
        {
            SearchViewModel model = new SearchViewModel
            {
                Form = form,
                Categories = await _categoryService.GetAllOptionsAsync()
            };

            if (ModelState.IsValid == false)
            {
                model.Error = "Please check the dates.";
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(model);
            }

            ServiceResult<PagedResult<ItemCard>> result = await _searchService.SearchAsync(new SearchQuery(
                Keyword: form.Q,
                CategoryId: form.Category,
                Location: form.Location,
                From: form.From,
                To: form.To,
                Type: form.Type,
                IncludeReturned: form.Returned,
                Page: form.Page < 1 ? 1 : form.Page));

            if (result.Succeeded == false)
            {
                model.Error = result.Message;
                Response.StatusCode = ToHttpStatus(result.Status);
                return View(model);
            }

            model.Result = result.Value;
            return View(model);
        }
    }

    public class SearchFormModel
    {
        public string? Q { get; set; }

        public int? Category { get; set; }

        public string? Location { get; set; }

        public DateTime? From { get; set; }

        public DateTime? To { get; set; }

        public ItemType? Type { get; set; }

        public bool Returned { get; set; }

        public int Page { get; set; } = 1;

        public bool HasFilters =>
            string.IsNullOrWhiteSpace(Q) == false || Category != null || string.IsNullOrWhiteSpace(Location) == false
            || From != null || To != null || Type != null || Returned;

        // Builds the query string for a page link, keeping the current filters.
        public Dictionary<string, string> RouteValues(int page)
        {
            Dictionary<string, string> values = new Dictionary<string, string>();

            if (string.IsNullOrWhiteSpace(Q) == false) values["q"] = Q;
            if (Category != null) values["category"] = Category.Value.ToString();
            if (string.IsNullOrWhiteSpace(Location) == false) values["location"] = Location;
            if (From != null) values["from"] = From.Value.ToString("yyyy-MM-dd");
            if (To != null) values["to"] = To.Value.ToString("yyyy-MM-dd");
            if (Type != null) values["type"] = Type.Value.ToString();
            if (Returned) values["returned"] = "true";
            values["page"] = page.ToString();

            return values;
        }
    }

    public class SearchViewModel
    {
        public SearchFormModel Form { get; set; } = new();

        public List<CategoryOption> Categories { get; set; } = new();

        public PagedResult<ItemCard>? Result { get; set; }

        public string? Error { get; set; }
    }
}
