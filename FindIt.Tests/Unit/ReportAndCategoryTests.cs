using FindIt.Business.Common;
using FindIt.Business.Reports;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Tests.Unit
{
    // Task S7: unit tests of ReportService (FR2, FR3, FR5, IF1).
    public class ReportServiceTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;

        public ReportServiceTests()
        {
            using var context = _db.CreateContext();
            _data = TestData.Seed(context);
        }

        public void Dispose() => _db.Dispose();

        private CreateReportInput Input(int? categoryId = null, DateTime? date = null, Microsoft.AspNetCore.Http.IFormFile? photo = null) =>
            new CreateReportInput(ItemType.Found, categoryId ?? _data.PhoneCategoryId, "Silver watch", "Gym", date ?? DateTime.UtcNow.Date, photo);

        [Fact]
        public async Task A_valid_report_is_saved_as_open()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Reports.CreateAsync(Input(), _data.StudentActor);

            Assert.True(result.Succeeded, result.Message);
            Item item = await context.Items.SingleAsync(i => i.Id == result.Value);
            Assert.Equal(ItemStatus.Open, item.Status);
            Assert.Equal(_data.Student.Id, item.ReportedById);
        }

        [Fact]
        public async Task A_report_with_a_photo_stores_only_the_file_name()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);
            var result = await services.Reports.CreateAsync(Input(photo: FakePhotoStorage.Image(1024)), _data.StudentActor);

            Item item = await context.Items.SingleAsync(i => i.Id == result.Value);
            Assert.NotNull(item.PhotoFileName);
            Assert.True(services.Photos.Files.ContainsKey(item.PhotoFileName!));
        }

        [Fact]
        public async Task A_too_large_photo_is_refused_with_413_and_nothing_is_saved()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);
            services.Photos.MaxBytes = 1000;
            int before = await context.Items.CountAsync();

            var result = await services.Reports.CreateAsync(Input(photo: FakePhotoStorage.Image(5000)), _data.StudentActor);

            Assert.Equal(ResultStatus.PayloadTooLarge, result.Status);
            Assert.Equal(before, await context.Items.CountAsync());
        }

        [Fact]
        public async Task If_the_photo_cannot_be_saved_the_report_is_not_created()
        {
            int before;
            using (var context = _db.CreateContext()) before = await context.Items.CountAsync();

            using (var context = _db.CreateContext())
            {
                var services = new Services(context);
                services.Photos.FailOnSave = true;
                await Assert.ThrowsAsync<IOException>(() => services.Reports.CreateAsync(Input(photo: FakePhotoStorage.Image(100)), _data.StudentActor));
            }

            using var check = _db.CreateContext();
            Assert.Equal(before, await check.Items.CountAsync());
        }

        [Fact]
        public async Task A_disabled_category_cannot_be_used_for_new_reports()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Reports.CreateAsync(Input(categoryId: _data.DisabledCategoryId), _data.StudentActor);
            Assert.Equal(ResultStatus.Invalid, result.Status);
        }

        [Fact]
        public async Task A_future_date_is_invalid()
        {
            using var context = _db.CreateContext();
            var result = await new Services(context).Reports.CreateAsync(Input(date: DateTime.UtcNow.Date.AddDays(10)), _data.StudentActor);
            Assert.Equal(ResultStatus.Invalid, result.Status);
        }

        [Fact]
        public async Task The_private_view_is_for_security_only()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);

            Assert.Equal(ResultStatus.Forbidden, (await services.Reports.GetPrivateViewAsync(_data.FoundItemId, _data.StudentActor)).Status);
            Assert.Equal(ResultStatus.Forbidden, (await services.Reports.GetPrivateViewAsync(_data.FoundItemId, _data.AdminActor)).Status);

            var view = await services.Reports.GetPrivateViewAsync(_data.FoundItemId, _data.OfficerActor);
            Assert.Equal(TestData.PrivateContents, view.Value!.PrivateDetails!.Contents);
        }

        [Fact]
        public async Task The_public_view_has_no_private_field()
        {
            using var context = _db.CreateContext();
            ItemPublicView? view = await new Services(context).Reports.GetPublicAsync(_data.FoundItemId, _data.Student.Id);

            Assert.NotNull(view);
            // The type itself has no property that could carry private text (ADR-005).
            string[] names = typeof(ItemPublicView).GetProperties().Select(p => p.Name).ToArray();
            Assert.DoesNotContain("Contents", names);
            Assert.DoesNotContain("DistinguishingMarks", names);
            Assert.DoesNotContain("PrivateDetails", names);
        }

        [Fact]
        public async Task Private_details_are_recorded_only_for_found_items()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);

            Assert.Equal(ResultStatus.Invalid, (await services.Reports.RecordPrivateDetailsAsync(_data.LostItemId, "a", "b", _data.OfficerActor)).Status);
            Assert.Equal(ResultStatus.Forbidden, (await services.Reports.RecordPrivateDetailsAsync(_data.FoundItemId, "a", "b", _data.StudentActor)).Status);
            Assert.True((await services.Reports.RecordPrivateDetailsAsync(_data.FoundItemId, "New contents", "New marks", _data.OfficerActor)).Succeeded);
        }

        [Fact]
        public void Item_status_can_only_move_forward()
        {
            using var context = _db.CreateContext();
            var reports = new Services(context).Reports;
            Item item = new Item { Status = ItemStatus.Open };

            Assert.Throws<InvalidOperationException>(() => reports.SetStatus(item, ItemStatus.Returned));
            reports.SetStatus(item, ItemStatus.ClaimApproved);
            reports.SetStatus(item, ItemStatus.Returned);
            Assert.Throws<InvalidOperationException>(() => reports.SetStatus(item, ItemStatus.Open));
        }
    }

    // Task Y6 / QAS7: categories are data.
    public class CategoryServiceTests : IDisposable
    {
        private readonly TestDb _db = new TestDb();
        private readonly TestData _data;

        public CategoryServiceTests()
        {
            using var context = _db.CreateContext();
            _data = TestData.Seed(context);
        }

        public void Dispose() => _db.Dispose();

        [Fact]
        public async Task A_new_category_is_available_at_once_and_a_disabled_one_stays_searchable()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);

            var add = await services.Categories.AddAsync("Sports equipment", _data.AdminActor);
            Assert.True(add.Succeeded);
            Assert.Contains(await services.Categories.GetActiveAsync(), c => c.Name == "Sports equipment");

            var disable = await services.Categories.SetActiveAsync(_data.PhoneCategoryId, false, _data.AdminActor);
            Assert.True(disable.Succeeded);
            Assert.DoesNotContain(await services.Categories.GetActiveAsync(), c => c.Id == _data.PhoneCategoryId);
            Assert.Contains(await services.Categories.GetAllOptionsAsync(), c => c.Id == _data.PhoneCategoryId);

            var search = await services.Search.SearchAsync(new Business.Search.SearchQuery(CategoryId: _data.PhoneCategoryId));
            Assert.True(search.Value!.TotalCount >= 2);
        }

        [Fact]
        public async Task Duplicate_names_conflict_and_only_admins_may_change_categories()
        {
            using var context = _db.CreateContext();
            var services = new Services(context);

            Assert.Equal(ResultStatus.Conflict, (await services.Categories.AddAsync("Phone", _data.AdminActor)).Status);
            Assert.Equal(ResultStatus.Forbidden, (await services.Categories.AddAsync("Hacked", _data.StudentActor)).Status);
            Assert.Equal(ResultStatus.Forbidden, (await services.Categories.AddAsync("Hacked", _data.OfficerActor)).Status);
            Assert.Equal(ResultStatus.Invalid, (await services.Categories.AddAsync("  ", _data.AdminActor)).Status);
        }
    }
}
