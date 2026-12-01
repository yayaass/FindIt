using FindIt.Business.Categories;
using FindIt.Business.Claims;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Business.Reports;
using FindIt.Business.Search;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using FindIt.Persistence.Storage;
using FindIt.Presentation.Filters;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindIt
{
    // Composition root. Everything is registered here; the layers themselves only know interfaces.
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // ---------- Presentation: MVC, antiforgery on every form ----------
            builder.Services.AddControllersWithViews(options =>
            {
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            });

            // ---------- Persistence: FindItDbContext (SQL Server by default, ADR-003) ----------
            // The provider is read when the context is created, so tests can switch to SQLite.
            builder.Services.AddDbContext<FindItDbContext>((serviceProvider, options) =>
            {
                IConfiguration config = serviceProvider.GetRequiredService<IConfiguration>();
                string provider = config["Database:Provider"] ?? "SqlServer";
                string connectionString = config.GetConnectionString("conString")
                    ?? throw new InvalidOperationException("Connection string 'conString' is missing.");

                if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
                {
                    options.UseSqlite(connectionString);
                }
                else
                {
                    options.UseSqlServer(connectionString);
                }
            });

            builder.Services.AddSingleton<IPhotoStorage, PhotoStorage>();
            builder.Services.AddSingleton(TimeProvider.System);

            // ---------- Identity and Authorization (FR1, ADR-002) ----------
            builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
                {
                    options.User.RequireUniqueEmail = true;
                    options.Password.RequiredLength = 8;
                    options.Password.RequireNonAlphanumeric = false;
                })
                .AddEntityFrameworkStores<FindItDbContext>()
                .AddDefaultTokenProviders()
                .AddClaimsPrincipalFactory<FindItClaimsPrincipalFactory>();

            // Role and account changes reach signed-in users within one minute.
            builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.SlidingExpiration = true;

                // Wrong role: a real 403 (shown by the status page), not a redirect (IF4, IF5).
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };

                // Not signed in: pages redirect to the login page, form posts get 401.
                options.Events.OnRedirectToLogin = context =>
                {
                    if (HttpMethods.IsGet(context.Request.Method))
                    {
                        context.Response.Redirect(context.RedirectUri);
                    }
                    else
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    }

                    return Task.CompletedTask;
                };
            });

            builder.Services.AddAuthorization(options =>
            {
                // Default deny: every endpoint needs a signed-in user unless it says [AllowAnonymous].
                options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

                options.AddPolicy(Policies.StudentOnly, p => p.RequireRole(RoleNames.Student));
                options.AddPolicy(Policies.SecurityOnly, p => p.RequireRole(RoleNames.Security));
                options.AddPolicy(Policies.AdminOnly, p => p.RequireRole(RoleNames.Administrator));
            });

            // The AuthorizationFilter of M2: logs every refused request (QAS1).
            builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, AuthorizationFilter>();

            // ---------- Business services of the six modules ----------
            builder.Services.AddScoped<IAuditLogService, AuditLogService>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ICategoryService, CategoryService>();
            builder.Services.AddScoped<IReportService, ReportService>();
            builder.Services.AddScoped<ISearchService, SearchService>();
            builder.Services.AddScoped<IClaimService, ClaimService>();
            builder.Services.AddScoped<INotificationService, NotificationService>();
            builder.Services.AddScoped<IOutboxMonitor, OutboxMonitor>();

            // ---------- Notifications: outbox worker and email sender (ADR-004) ----------
            builder.Services.Configure<NotificationOptions>(builder.Configuration.GetSection(NotificationOptions.SectionName));
            builder.Services.AddSingleton<EmailOutageSwitch>();
            builder.Services.AddSingleton<FakeEmailSender>();
            builder.Services.AddSingleton<SmtpEmailSender>();
            builder.Services.AddSingleton<IEmailSender>(sp =>
            {
                string mode = sp.GetRequiredService<IConfiguration>()[$"{NotificationOptions.SectionName}:Mode"] ?? "Fake";
                return mode.Equals("Smtp", StringComparison.OrdinalIgnoreCase)
                    ? sp.GetRequiredService<SmtpEmailSender>()
                    : sp.GetRequiredService<FakeEmailSender>();
            });
            builder.Services.AddSingleton<NotificationWorker>();
            builder.Services.AddHostedService(sp => sp.GetRequiredService<NotificationWorker>());

            var app = builder.Build();

            // ---------- Database, roles, demo accounts, categories, demo data ----------
            using (var scope = app.Services.CreateScope())
            {
                await DbSeeder.SeedAsync(scope.ServiceProvider);

                // QAS3: "dotnet run -- --seed-load 10000" adds load-test reports and exits.
                int seedIndex = Array.IndexOf(args, "--seed-load");
                if (seedIndex >= 0)
                {
                    int count = seedIndex + 1 < args.Length && int.TryParse(args[seedIndex + 1], out int n) ? n : 10000;
                    await LoadTestDataSeeder.SeedAsync(scope.ServiceProvider, count);
                    return;
                }
            }

            // ---------- HTTP pipeline ----------
            if (app.Environment.IsDevelopment() == false)
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            // 400, 401, 403, 404, 409, 413 -> friendly page with the same status code
            app.UseStatusCodePagesWithReExecute("/status/{0}");

            if (app.Configuration.GetValue<bool?>("UseHttpsRedirection") ?? true)
            {
                app.UseHttpsRedirection();
            }

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets().AllowAnonymous();
            app.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            await app.RunAsync();
        }
    }
}
