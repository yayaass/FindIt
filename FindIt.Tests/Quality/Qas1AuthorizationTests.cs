using System.Diagnostics;
using System.Net;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Tests.Quality
{
    // Task Y7 - QAS1 evidence (ADR-002, risk R3).
    //
    // Method: signed-in users of the wrong role send direct HTTP requests (bypassing the user interface,
    // with a valid antiforgery token so the role is the only reason to refuse) to EVERY security-only and
    // admin-only endpoint. Target: 100% rejected, 0 changes to claims, items, categories or roles,
    // every attempt in the security log.
    public class Qas1AuthorizationTests
    {
        private readonly ITestOutputHelper _output;

        public Qas1AuthorizationTests(ITestOutputHelper output)
        {
            _output = output;
        }

        private sealed record Attempt(string Who, string Method, string Url, Dictionary<string, string>? Form = null);

        [Fact]
        public async Task Every_unauthorized_direct_request_is_rejected_logged_and_changes_nothing()
        {
            using FindItWebFactory app = new FindItWebFactory();

            int claimId = app.Query(db => db.Claims.First(c => c.Status == ClaimStatus.Pending).Id);
            int itemId = app.Query(db => db.Items.First(i => i.Status == ItemStatus.ClaimApproved).Id);
            int categoryId = app.Query(db => db.Categories.First().Id);
            string studentId = app.Query(db => db.Users.Single(u => u.Email == "student@findit.test").Id);
            string securityId = app.Query(db => db.Users.Single(u => u.Email == "security@findit.test").Id);

            string Snapshot() => app.Query(db => string.Join("|",
                string.Join(",", db.Claims.OrderBy(c => c.Id).AsEnumerable().Select(c => c.Id + ":" + c.Status + ":" + c.DecisionReason)),
                string.Join(",", db.Items.OrderBy(i => i.Id).AsEnumerable().Select(i => i.Id + ":" + i.Status)),
                string.Join(",", db.Categories.OrderBy(c => c.Id).AsEnumerable().Select(c => c.Id + ":" + c.Name + ":" + c.IsActive)),
                string.Join(",", db.UserRoles.OrderBy(r => r.UserId).AsEnumerable().Select(r => r.UserId + ":" + r.RoleId)),
                string.Join(",", db.ItemPrivateDetails.OrderBy(p => p.ItemId).AsEnumerable().Select(p => p.ItemId + ":" + p.Contents)),
                db.OutboxEvents.Count()));

            List<Attempt> securityOnly = new()
            {
                new("", "GET", "/security/claims"),
                new("", "GET", $"/security/claims/{claimId}"),
                new("", "POST", $"/security/claims/{claimId}/decision", new() { ["Decision"] = "Approve", ["Reason"] = "self-approval" }),
                new("", "POST", $"/security/claims/{claimId}/decision", new() { ["Decision"] = "Reject", ["Reason"] = "sabotage" }),
                new("", "GET", "/security/items"),
                new("", "GET", $"/security/items/{itemId}"),
                new("", "POST", $"/security/items/{itemId}/details", new() { ["Details.Contents"] = "x", ["Details.DistinguishingMarks"] = "y" }),
                new("", "POST", $"/security/items/{itemId}/return")
            };

            List<Attempt> adminOnly = new()
            {
                new("", "GET", "/admin/users"),
                new("", "POST", $"/admin/users/{studentId}/role", new() { ["role"] = RoleNames.Administrator }),
                new("", "POST", $"/admin/users/{securityId}/active", new() { ["isActive"] = "false" }),
                new("", "GET", "/admin/categories"),
                new("", "POST", "/admin/categories", new() { ["name"] = "Injected" }),
                new("", "POST", $"/admin/categories/{categoryId}/rename", new() { ["name"] = "Renamed" }),
                new("", "POST", $"/admin/categories/{categoryId}/active", new() { ["isActive"] = "false" }),
                new("", "GET", "/admin/system"),
                new("", "POST", "/admin/system/outage", new() { ["on"] = "true" }),
                new("", "POST", "/admin/system/retry")
            };

            List<(string Who, HttpClient Client, string TokenPage, List<Attempt> Targets)> actors = new()
            {
                ("student", await app.StudentAsync(), "/items/new", securityOnly.Concat(adminOnly).ToList()),
                ("security", await app.SecurityAsync(), "/security/claims", adminOnly),
                ("admin", await app.AdminAsync(), "/admin/users", securityOnly)
            };

            string before = Snapshot();
            int loggedBefore = app.Query(db => db.AuditLogEntries.Count(a => a.EntryType == AuditEntryType.AccessDenied));

            List<string> lines = new List<string>();
            int total = 0, rejected = 0;
            Stopwatch watch = Stopwatch.StartNew();

            foreach (var actor in actors)
            {
                string token = await FindItWebFactory.TokenAsync(actor.Client, actor.TokenPage);

                foreach (Attempt attempt in actor.Targets)
                {
                    HttpResponseMessage response = attempt.Method == "GET"
                        ? await actor.Client.GetAsync(attempt.Url)
                        : await FindItWebFactory.PostFormAsync(actor.Client, attempt.Url, token, attempt.Form is null ? null : new Dictionary<string, string>(attempt.Form));

                    total++;
                    bool refused = response.StatusCode == HttpStatusCode.Forbidden;
                    if (refused) rejected++;
                    lines.Add($"{(refused ? "REJECTED" : "ALLOWED!"),-9} {(int)response.StatusCode} {actor.Who,-8} {attempt.Method,-4} {attempt.Url}");
                }
            }

            // Anonymous direct posts are refused too (401)
            HttpClient anonymous = app.NewClient();
            foreach (string url in new[] { $"/security/claims/{claimId}/decision", $"/security/items/{itemId}/return", "/admin/categories" })
            {
                HttpResponseMessage response = await anonymous.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string>()));
                total++;
                bool refused = response.StatusCode == HttpStatusCode.Unauthorized;
                if (refused) rejected++;
                lines.Add($"{(refused ? "REJECTED" : "ALLOWED!"),-9} {(int)response.StatusCode} {"anon",-8} POST {url}");
            }

            watch.Stop();

            string after = Snapshot();
            int logged = app.Query(db => db.AuditLogEntries.Count(a => a.EntryType == AuditEntryType.AccessDenied)) - loggedBefore;

            List<string> report = new List<string>
            {
                "QAS1 unauthorized requests (task Y7)",
                $"Direct requests sent: {total} (every security-only and admin-only endpoint, wrong roles and anonymous)",
                $"Rejected: {rejected}/{total} ({100.0 * rejected / total:0.#}%)",
                $"Changes to claims, items, categories, roles, private details, outbox: {(before == after ? 0 : 1)}",
                $"Security log entries written: {logged}/{total}",
                $"Duration: {watch.ElapsedMilliseconds} ms",
                $"Result: {(rejected == total && before == after && logged == total ? "MET" : "NOT MET")}",
                ""
            };
            report.AddRange(lines);

            string path = Evidence.Write("QAS1-authorization.txt", report);
            report.ForEach(_output.WriteLine);
            _output.WriteLine($"Written to {path}");

            Assert.True(total >= 20);
            Assert.Equal(total, rejected);
            Assert.Equal(before, after);
            Assert.Equal(total, logged);
        }
    }
}
