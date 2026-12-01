using System.Reflection;
using FindIt.Presentation.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NetArchTest.Rules;

namespace FindIt.Tests.Architecture
{
    // Task Y8 - architecture conformance and erosion prevention (ADR-001, ADR-002, ADR-005, risks R3, R5).
    // These tests fail the build of the test run as soon as someone breaks a layer or module rule.
    public class ArchitectureTests
    {
        private static readonly Assembly App = typeof(FindIt.Program).Assembly;

        private static string Describe(TestResult result) =>
            result.IsSuccessful ? "" : "Violations: " + string.Join(", ", result.FailingTypeNames ?? new List<string>());

        // ---------- Closed layers (ADR-001) ----------

        [Fact]
        public void Presentation_never_uses_the_database_context_or_the_photo_folder()
        {
            TestResult result = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Presentation")
                .ShouldNot().HaveDependencyOnAny("FindIt.Persistence.Context", "FindIt.Persistence.Storage", "Microsoft.EntityFrameworkCore")
                .GetResult();

            Assert.True(result.IsSuccessful, Describe(result));
        }

        [Fact]
        public void Business_never_depends_on_presentation()
        {
            TestResult result = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Business")
                .ShouldNot().HaveDependencyOnAny("FindIt.Presentation", "Microsoft.AspNetCore.Mvc")
                .GetResult();

            Assert.True(result.IsSuccessful, Describe(result));
        }

        [Fact]
        public void Persistence_never_calls_a_higher_layer()
        {
            TestResult result = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Persistence")
                .ShouldNot().HaveDependencyOnAny("FindIt.Business", "FindIt.Presentation")
                .GetResult();

            Assert.True(result.IsSuccessful, Describe(result));
        }

        // ---------- Module and data rules (ADR-005, component view) ----------

        [Fact]
        public void Only_ReportService_reads_the_private_details_in_the_business_layer()
        {
            List<string> outsiders = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Business")
                .And().HaveDependencyOn("FindIt.Persistence.Entities.ItemPrivateDetails")
                .GetTypes()
                .Select(t => t.FullName!)
                .Where(name => name.StartsWith("FindIt.Business.Reports.ReportService") == false)
                .ToList();

            Assert.True(outsiders.Count == 0, "Only ReportService may use ItemPrivateDetails. Found: " + string.Join(", ", outsiders));
        }

        [Fact]
        public void Search_reads_items_and_categories_only()
        {
            TestResult result = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Business.Search")
                .ShouldNot().HaveDependencyOnAny(
                    "FindIt.Persistence.Entities.ItemPrivateDetails",
                    "FindIt.Persistence.Entities.Claim",
                    "FindIt.Persistence.Entities.ApplicationUser",
                    "FindIt.Business.Claims")
                .GetResult();

            Assert.True(result.IsSuccessful, Describe(result));
        }

        [Fact]
        public void The_claim_workflow_does_not_know_the_email_provider()
        {
            TestResult result = Types.InAssembly(App)
                .That().ResideInNamespace("FindIt.Business.Claims")
                .ShouldNot().HaveDependencyOnAny("FindIt.Business.Notifications.SmtpEmailSender", "FindIt.Business.Notifications.IEmailSender", "System.Net.Mail")
                .GetResult();

            Assert.True(result.IsSuccessful, Describe(result));
        }

        [Fact]
        public void Only_SmtpEmailSender_talks_to_the_email_service()
        {
            List<string> users = Types.InAssembly(App)
                .That().HaveDependencyOn("System.Net.Mail")
                .GetTypes()
                .Select(t => t.FullName!)
                .Where(n => n.StartsWith("FindIt.Business.Notifications.SmtpEmailSender") == false)
                .ToList();

            Assert.True(users.Count == 0, "Only SmtpEmailSender may use System.Net.Mail. Found: " + string.Join(", ", users));
        }

        // ---------- Default deny (ADR-002, risk R3) ----------

        private static IEnumerable<(Type Controller, MethodInfo Action)> Actions() =>
            App.GetTypes()
                .Where(t => typeof(Controller).IsAssignableFrom(t) && t.IsAbstract == false)
                .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(m => m.IsSpecialName == false && m.GetCustomAttribute<NonActionAttribute>() == null)
                    .Select(m => (t, m)));

        [Fact]
        public void Only_the_login_register_and_status_pages_are_anonymous()
        {
            string[] allowed =
            {
                "AccountController.Login", "AccountController.Register", "AccountController.AccessDenied",
                "HomeController.Status", "HomeController.Error"
            };

            List<string> anonymous = Actions()
                .Where(a => a.Action.GetCustomAttribute<AllowAnonymousAttribute>() != null
                            || a.Controller.GetCustomAttribute<AllowAnonymousAttribute>() != null)
                .Select(a => $"{a.Controller.Name}.{a.Action.Name}")
                .Distinct()
                .ToList();

            List<string> unexpected = anonymous.Except(allowed).ToList();
            Assert.True(unexpected.Count == 0, "Unexpected anonymous actions: " + string.Join(", ", unexpected));
        }

        [Theory]
        [InlineData("SecurityController", Policies.SecurityOnly)]
        [InlineData("AdminController", Policies.AdminOnly)]
        [InlineData("ClaimController", Policies.StudentOnly)]
        public void Role_restricted_controllers_declare_their_policy(string controllerName, string policy)
        {
            Type controller = App.GetTypes().Single(t => t.Name == controllerName);
            AuthorizeAttribute? attribute = controller.GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(attribute);
            Assert.Equal(policy, attribute!.Policy);
        }

        // ---------- Pass-through requests (risk R9) ----------

        [Fact]
        public void Pass_through_actions_stay_a_small_share()
        {
            // An action is a "sinkhole" when its service call applies no rule (no role check,
            // no validation, no public/private selection, no transaction). The list below is
            // maintained by hand and explained in docs/M3-Conformance.md.
            string[] passThrough =
            {
                "ReportController.Mine", "ReportController.Photo", "ClaimController.Mine",
                "AdminController.Users", "AdminController.Categories", "AdminController.SystemPage"
            };

            int total = Actions().Select(a => $"{a.Controller.Name}.{a.Action.Name}").Distinct().Count();
            double share = passThrough.Length / (double)total;

            Assert.True(share < 0.8, $"{passThrough.Length} of {total} actions are pass-throughs ({share:P0}); the lecture warns at 80%.");
        }
    }
}
