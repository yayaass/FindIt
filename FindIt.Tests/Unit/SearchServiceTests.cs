using FindIt.Business.Common;
using FindIt.Business.Search;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;

namespace FindIt.Tests.Unit
{
    // Task S7: unit tests of SearchService (FR4, IF2, QAS2, QAS7).
    public class SearchServiceTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;

        public SearchServiceTests()
        {
            using var context = _db.CreateContext();
            _data = TestData.Seed(context);

            for (int i = 0; i < 30; i++)
            {
                context.Items.Add(new Item
                {
                    Type = i % 2 == 0 ? ItemType.Found : ItemType.Lost,
                    CategoryId = _data.PhoneCategoryId,
                    Description = $"Bulk item {i}",
                    Location = i % 3 == 0 ? "Gym" : "Library",
                    EventDate = DateTime.UtcNow.Date.AddDays(-i),
                    Status = ItemStatus.Open,
                    ReportedById = _data.Student.Id,
                    CreatedAt = DateTime.UtcNow
                });
            }

            context.SaveChanges();
        }

        public void Dispose() => _db.Dispose();

        private async Task<PagedResult<ItemCard>> Search(SearchQuery query)
        {
            using var context = _db.CreateContext();
            var result = await new SearchService(context).SearchAsync(query);
            Assert.True(result.Succeeded, result.Message);
            return result.Value!;
        }

        [Fact]
        public async Task Keyword_matches_public_description()
        {
            var result = await Search(new SearchQuery(Keyword: "blue case"));
            Assert.Single(result.Items);
            Assert.Equal(_data.FoundItemId, result.Items[0].Id);
        }

        [Fact]
        public async Task Words_that_exist_only_in_private_details_return_nothing_QAS2()
        {
            Assert.Equal(0, (await Search(new SearchQuery(Keyword: "zebracode"))).TotalCount);
            Assert.Equal(0, (await Search(new SearchQuery(Keyword: "retriever"))).TotalCount);
            Assert.Equal(0, (await Search(new SearchQuery(Keyword: "battery"))).TotalCount);
        }

        [Fact]
        public async Task Results_are_paginated()
        {
            var page1 = await Search(new SearchQuery(PageSize: 10, Page: 1));
            var page2 = await Search(new SearchQuery(PageSize: 10, Page: 2));

            Assert.Equal(10, page1.Items.Count);
            Assert.Equal(10, page2.Items.Count);
            Assert.Empty(page1.Items.Select(i => i.Id).Intersect(page2.Items.Select(i => i.Id)));
            Assert.True(page1.TotalPages >= 4);
        }

        [Fact]
        public async Task Filters_by_type_location_and_date()
        {
            var found = await Search(new SearchQuery(Type: ItemType.Found, PageSize: 50));
            Assert.All(found.Items, i => Assert.Equal(ItemType.Found, i.Type));

            var gym = await Search(new SearchQuery(Location: "Gym", PageSize: 50));
            Assert.All(gym.Items, i => Assert.Contains("Gym", i.Location));

            DateTime from = DateTime.UtcNow.Date.AddDays(-3);
            var recent = await Search(new SearchQuery(From: from, PageSize: 50));
            Assert.All(recent.Items, i => Assert.True(i.EventDate >= from));
        }

        [Fact]
        public async Task From_after_to_is_invalid()
        {
            using var context = _db.CreateContext();
            var result = await new SearchService(context).SearchAsync(new SearchQuery(From: DateTime.Today, To: DateTime.Today.AddDays(-5)));
            Assert.Equal(ResultStatus.Invalid, result.Status);
        }

        [Fact]
        public async Task Reports_in_a_disabled_category_remain_searchable_QAS7()
        {
            var result = await Search(new SearchQuery(CategoryId: _data.DisabledCategoryId));
            Assert.Single(result.Items);
            Assert.Equal("Red umbrella", result.Items[0].Description);
        }
    }
}
