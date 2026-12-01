using System.Net;
using FindIt.Persistence.Entities;
using FindIt.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Tests.Integration
{
    // Task R7 - the integration test across component boundaries:
    // browser request -> AuthorizationFilter -> controller -> ClaimService -> ReportService ->
    // AuditLogService -> NotificationService -> FindItDbContext -> database -> NotificationWorker -> IEmailSender.
    public class ClaimWorkflowIntegrationTests
    {
        [Fact]
        public async Task Student_claims_security_approves_email_is_sent_item_is_returned()
        {
            using FindItWebFactory app = new FindItWebFactory();
            int itemId = app.Query(db => db.Items.Single(i => i.Description == "Three keys on a red lanyard").Id);

            // 1. Student opens the item and submits a claim (FR5, FR6, IF3)
            HttpClient student = await app.StudentAsync();
            HttpResponseMessage page = await student.GetAsync($"/items/{itemId}");
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);

            string token = await FindItWebFactory.TokenAsync(student, $"/items/{itemId}/claim");
            HttpResponseMessage submit = await FindItWebFactory.PostFormAsync(student, $"/items/{itemId}/claims", token,
                new() { ["ProofDescription"] = "Hyundai car key, two door keys and a small Eiffel Tower keychain." });

            Assert.Equal(HttpStatusCode.SeeOther, submit.StatusCode);
            Assert.Equal($"/items/{itemId}", submit.Headers.Location!.OriginalString);

            int claimId = app.Query(db => db.Claims.Single(c => c.ItemId == itemId && c.Status == ClaimStatus.Pending).Id);

            // 2. Security reviews the claim next to the private details (FR7)
            HttpClient security = await app.SecurityAsync();
            string review = await security.GetStringAsync($"/security/claims/{claimId}");
            Assert.Contains("Eiffel Tower keychain attached to the lanyard", review);

            // 3. Security approves (IF4): one transaction for claim, item, history and outbox (ADR-006)
            string securityToken = await FindItWebFactory.TokenAsync(security, $"/security/claims/{claimId}");
            HttpResponseMessage decide = await FindItWebFactory.PostFormAsync(security, $"/security/claims/{claimId}/decision", securityToken,
                new() { ["Decision"] = "Approve", ["Reason"] = "Keychain and keys match. Bring your ID." });

            Assert.Equal(HttpStatusCode.SeeOther, decide.StatusCode);

            var state = app.Query(db => new
            {
                Claim = db.Claims.AsNoTracking().Single(c => c.Id == claimId),
                Item = db.Items.AsNoTracking().Single(i => i.Id == itemId),
                History = db.AuditLogEntries.Count(a => a.ClaimId == claimId && a.EntryType == AuditEntryType.ClaimDecided),
                Outbox = db.OutboxEvents.AsNoTracking().Single(o => o.ClaimId == claimId)
            });

            Assert.Equal(ClaimStatus.Approved, state.Claim.Status);
            Assert.Equal(ItemStatus.ClaimApproved, state.Item.Status);
            Assert.Equal(1, state.History);
            Assert.Equal(OutboxStatus.Pending, state.Outbox.Status);

            // 4. The worker sends the email through IEmailSender (FR9, ADR-004)
            var run = await app.RunNotificationWorkerAsync();
            Assert.True(run.Sent >= 1);
            Assert.Contains(app.FakeEmail.Delivered, e => e.To == "student@findit.test" && e.Subject.Contains("approved"));
            Assert.Equal(OutboxStatus.Sent, app.Query(db => db.OutboxEvents.AsNoTracking().Single(o => o.ClaimId == claimId).Status));

            // 5. The student sees the decision (FR12)
            string mine = await student.GetStringAsync("/claims/mine");
            Assert.Contains("Keychain and keys match", mine);

            // 6. Security hands the item over (FR8, IF5)
            securityToken = await FindItWebFactory.TokenAsync(security, $"/security/items/{itemId}");
            HttpResponseMessage handover = await FindItWebFactory.PostFormAsync(security, $"/security/items/{itemId}/return", securityToken);
            Assert.Equal(HttpStatusCode.SeeOther, handover.StatusCode);
            Assert.Equal(ItemStatus.Returned, app.Query(db => db.Items.AsNoTracking().Single(i => i.Id == itemId).Status));

            // 7. Repeating the decision is refused with 409 and changes nothing (ADR-006)
            securityToken = await FindItWebFactory.TokenAsync(security, $"/security/claims/{claimId}");
            HttpResponseMessage again = await FindItWebFactory.PostFormAsync(security, $"/security/claims/{claimId}/decision", securityToken,
                new() { ["Decision"] = "Reject", ["Reason"] = "Second try" });
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(1, app.Query(db => db.OutboxEvents.Count(o => o.ClaimId == claimId)));
        }

        [Fact]
        public async Task Student_reports_a_found_item_and_it_appears_in_search()
        {
            using FindItWebFactory app = new FindItWebFactory();
            HttpClient student = await app.StudentAsync();
            int categoryId = app.Query(db => db.Categories.Single(c => c.Name == "Other").Id);

            string token = await FindItWebFactory.TokenAsync(student, "/items/new?type=Found");
            using MultipartFormDataContent form = new MultipartFormDataContent
            {
                { new StringContent("Found"), "Form.Type" },
                { new StringContent(categoryId.ToString()), "Form.CategoryId" },
                { new StringContent("Purple umbrella with a wooden handle"), "Form.Description" },
                { new StringContent("Building C entrance"), "Form.Location" },
                { new StringContent(DateTime.Today.ToString("yyyy-MM-dd")), "Form.EventDate" },
                { new StringContent(token), "__RequestVerificationToken" }
            };

            HttpResponseMessage response = await student.PostAsync("/items", form);
            Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);

            string results = await student.GetStringAsync("/items?q=umbrella");
            Assert.Contains("Purple umbrella with a wooden handle", results);
        }

        [Fact]
        public async Task Invalid_report_returns_400_and_shows_the_form_again()
        {
            using FindItWebFactory app = new FindItWebFactory();
            HttpClient student = await app.StudentAsync();
            string token = await FindItWebFactory.TokenAsync(student, "/items/new");

            using MultipartFormDataContent form = new MultipartFormDataContent
            {
                { new StringContent("Found"), "Form.Type" },
                { new StringContent(token), "__RequestVerificationToken" }
            };

            HttpResponseMessage response = await student.PostAsync("/items", form);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains("Please describe the item", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Anonymous_users_are_sent_to_the_login_page()
        {
            using FindItWebFactory app = new FindItWebFactory();
            HttpResponseMessage response = await app.NewClient().GetAsync("/items");
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Account/Login", response.Headers.Location!.OriginalString);
        }
    }
}
