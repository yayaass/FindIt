using System.Net;
using System.Text.RegularExpressions;
using FindIt.Business.Notifications;
using FindIt.Persistence.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FindIt.Tests.Support
{
    // Starts the whole web application in memory (all layers, real HTTP pipeline, real authorization,
    // real antiforgery) on a private SQLite database that the DbSeeder fills with the demo data.
    public sealed class FindItWebFactory : WebApplicationFactory<Program>
    {
        private readonly string _name = $"findit_{Guid.NewGuid():N}";
        private readonly SqliteConnection _keepAlive;

        public FindItWebFactory()
        {
            _keepAlive = new SqliteConnection(ConnectionString);
            _keepAlive.Open();
        }

        public string ConnectionString => $"Data Source=file:{_name}?mode=memory&cache=shared";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Database:Provider"] = "Sqlite",
                    ["ConnectionStrings:conString"] = ConnectionString,
                    ["Seed:DemoData"] = "true",
                    ["UseHttpsRedirection"] = "false",
                    ["Storage:PhotoFolder"] = Path.Combine(Path.GetTempPath(), _name),
                    ["Email:Mode"] = "Fake",
                    ["Email:FakeOutputFolder"] = "",
                    ["Email:WorkerEnabled"] = "false"
                });
            });
        }

        public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        public async Task<HttpClient> SignInAsync(string email, string password)
        {
            HttpClient client = NewClient();
            string token = await TokenAsync(client, "/Account/Login");

            HttpResponseMessage response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = email,
                ["Password"] = password,
                ["__RequestVerificationToken"] = token
            }));

            if (response.StatusCode != HttpStatusCode.Redirect)
            {
                throw new InvalidOperationException($"Login of {email} failed: {(int)response.StatusCode}");
            }

            return client;
        }

        public Task<HttpClient> StudentAsync() => SignInAsync("student@findit.test", "Student@123");

        public Task<HttpClient> OmarAsync() => SignInAsync("omar@findit.test", "Student@123");

        public Task<HttpClient> SecurityAsync() => SignInAsync("security@findit.test", "Security@123");

        public Task<HttpClient> AdminAsync() => SignInAsync("admin@findit.test", "Admin@123");

        // Reads the antiforgery token from a page the client may open.
        public static async Task<string> TokenAsync(HttpClient client, string url)
        {
            string html = await client.GetStringAsync(url);
            Match match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");

            if (match.Success == false)
            {
                match = Regex.Match(html, "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"");
            }

            if (match.Success == false)
            {
                throw new InvalidOperationException($"No antiforgery token on {url}");
            }

            return match.Groups[1].Value;
        }

        public static Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, string token, Dictionary<string, string>? fields = null)
        {
            Dictionary<string, string> form = fields ?? new Dictionary<string, string>();
            form["__RequestVerificationToken"] = token;
            return client.PostAsync(url, new FormUrlEncodedContent(form));
        }

        public T Query<T>(Func<FindItDbContext, T> query)
        {
            using IServiceScope scope = Services.CreateScope();
            FindItDbContext context = scope.ServiceProvider.GetRequiredService<FindItDbContext>();
            return query(context);
        }

        public Task<OutboxRunResult> RunNotificationWorkerAsync() =>
            Services.GetRequiredService<NotificationWorker>().ProcessDueEventsAsync();

        public FakeEmailSender FakeEmail => Services.GetRequiredService<FakeEmailSender>();

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _keepAlive.Dispose();
        }
    }
}
