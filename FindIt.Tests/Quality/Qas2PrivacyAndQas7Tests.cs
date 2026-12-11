using System.Diagnostics;
using System.Net;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;

namespace FindIt.Tests.Quality
{
    // Task S6 - QAS2 evidence (ADR-005, risk R2).
    //
    // Method: a student opens every student-accessible page (dashboard, search, every item page, claim
    // form, own reports, own claims) and searches for words that exist only in private details.
    // Target: 0 private fields and 0 claims of other users in any response; 0 search results from private text.
    public class Qas2PrivacyTests
    {
        private readonly ITestOutputHelper _output;

        public Qas2PrivacyTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public async Task Student_responses_never_contain_private_details_or_other_students_claims()
        {
            using FindItWebFactory app = new FindItWebFactory();
            HttpClient student = await app.StudentAsync();

            // Every private sentence stored by security, and every claim text written by another student
            List<string> secrets = app.Query(db =>
                db.ItemPrivateDetails.Select(p => p.Contents).ToList()
                    .Concat(db.ItemPrivateDetails.Select(p => p.DistinguishingMarks).ToList())
                    .Concat(db.Claims.Where(c => c.Claimant.Email != "student@findit.test").Select(c => c.ProofDescription).ToList())
                    .ToList());

            List<int> itemIds = app.Query(db => db.Items.Select(i => i.Id).ToList());
            List<int> foundIds = app.Query(db => db.Items.Where(i => i.Type == ItemType.Found).Select(i => i.Id).ToList());

            List<string> urls = new List<string> { "/", "/items", "/items?returned=true", "/items?type=Found", "/items/mine", "/claims/mine", "/items/new" };
            urls.AddRange(itemIds.Select(id => $"/items/{id}"));
            urls.AddRange(foundIds.Select(id => $"/items/{id}/claim"));

            // Words that appear only in private details
            string[] privateWords = { "Hyundai", "Eiffel", "7QX", "embossed", "retriever", "transport cards", "zipper" };
            urls.AddRange(privateWords.Select(w => $"/items?q={Uri.EscapeDataString(w)}"));

            int leaks = 0, searchHits = 0, pages = 0;
            List<string> lines = new List<string>();

            foreach (string url in urls)
            {
                HttpResponseMessage response = await student.GetAsync(url);
                string html = await response.Content.ReadAsStringAsync();
                pages++;

                foreach (string secret in secrets)
                {
                    if (html.Contains(System.Net.WebUtility.HtmlEncode(secret)) || html.Contains(secret))
                    {
                        leaks++;
                        lines.Add($"LEAK on {url}: \"{secret[..Math.Min(40, secret.Length)]}...\"");
                    }
                }

                if (url.StartsWith("/items?q=") && html.Contains("No items match your search") == false)
                {
                    searchHits++;
                    lines.Add($"SEARCH HIT for private word: {url}");
                }
            }

            // The private view itself is refused to students
            HttpStatusCode privateView = (await student.GetAsync($"/security/items/{foundIds[0]}")).StatusCode;

            List<string> report = new List<string>
            {
                "QAS2 privacy (task S6)",
                $"Student-accessible responses checked: {pages}",
                $"Private sentences and foreign claim texts searched for in every response: {secrets.Count}",
                $"Private fields or foreign claims found in responses: {leaks} (target: 0)",
                $"Searches for private-only words: {privateWords.Length}, results caused by private text: {searchHits} (target: 0)",
                $"Student opening the security item view: {(int)privateView}",
                $"Result: {(leaks == 0 && searchHits == 0 && privateView == HttpStatusCode.Forbidden ? "MET" : "NOT MET")}"
            };
            report.AddRange(lines);

            string path = Evidence.Write("QAS2-privacy.txt", report);
            report.ForEach(_output.WriteLine);
            _output.WriteLine($"Written to {path}");

            Assert.Equal(0, leaks);
            Assert.Equal(0, searchHits);
            Assert.Equal(HttpStatusCode.Forbidden, privateView);
        }
    }

    // Task Y7 - QAS7 evidence (categories stored as data).
    public class Qas7CategoryChangeTests
    {
        private readonly ITestOutputHelper _output;

        public Qas7CategoryChangeTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public async Task Admin_adds_and_disables_a_category_while_running_with_no_code_change()
        {
            using FindItWebFactory app = new FindItWebFactory();
            HttpClient admin = await app.AdminAsync();
            HttpClient student = await app.StudentAsync();

            int keysId = app.Query(db => db.Categories.Single(c => c.Name == "Keys").Id);
            int keysReports = app.Query(db => db.Items.Count(i => i.CategoryId == keysId && i.Status != ItemStatus.Returned));

            Stopwatch watch = Stopwatch.StartNew();

            string token = await FindItWebFactory.TokenAsync(admin, "/admin/categories");
            HttpResponseMessage add = await FindItWebFactory.PostFormAsync(admin, "/admin/categories", token, new() { ["name"] = "Sports equipment" });
            HttpResponseMessage disable = await FindItWebFactory.PostFormAsync(admin, $"/admin/categories/{keysId}/active", token, new() { ["isActive"] = "false" });

            watch.Stop();

            string form = await student.GetStringAsync("/items/new");
            string searchFilters = await student.GetStringAsync("/items");
            string keysSearch = await student.GetStringAsync($"/items?category={keysId}");
            int keysFound = app.Query(db => db.Items.Count(i => i.CategoryId == keysId));

            bool newInForm = form.Contains("Sports equipment");
            bool newInSearch = searchFilters.Contains("Sports equipment");
            bool disabledGoneFromForm = form.Contains($"value=\"{keysId}\"") == false;
            bool oldReportsSearchable = keysSearch.Contains("No items match") == false && keysReports > 0;

            List<string> report = new List<string>
            {
                "QAS7 add and disable a category (task Y7, automated part)",
                $"Admin requests: add -> {(int)add.StatusCode}, disable -> {(int)disable.StatusCode}",
                $"Time for the two changes (server side): {watch.ElapsedMilliseconds} ms",
                $"Code changes: 0, redeployments: 0 (same running application)",
                $"New category in the report form: {newInForm}; in the search filters: {newInSearch}",
                $"Disabled category removed from the report form: {disabledGoneFromForm}",
                $"Existing reports in the disabled category still searchable: {oldReportsSearchable} ({keysFound} report(s))",
                $"Result: {(newInForm && newInSearch && disabledGoneFromForm && oldReportsSearchable ? "MET" : "NOT MET")}",
                "The timed human exercise (under 5 minutes) is described in docs/M3-Evidence.md."
            };

            string path = Evidence.Write("QAS7-category-change.txt", report);
            report.ForEach(_output.WriteLine);
            _output.WriteLine($"Written to {path}");

            Assert.Equal(HttpStatusCode.SeeOther, add.StatusCode);
            Assert.Equal(HttpStatusCode.SeeOther, disable.StatusCode);
            Assert.True(newInForm);
            Assert.True(newInSearch);
            Assert.True(disabledGoneFromForm);
            Assert.True(oldReportsSearchable);
        }
    }
}
