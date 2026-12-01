using System.Diagnostics;
using FindIt.Business.Categories;
using FindIt.Business.Common;
using FindIt.Business.Claims;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Business.Reports;
using FindIt.Persistence.Entities;
using FindIt.Presentation.Filters;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Home
{
    // The dashboard: one page per role, built from the services of the modules.
    public class HomeController : FindItController
    {
        private readonly IReportService _reportService;
        private readonly IClaimService _claimService;
        private readonly IUserService _userService;
        private readonly ICategoryService _categoryService;
        private readonly IOutboxMonitor _outboxMonitor;
        private readonly IAuditLogService _auditLog;

        public HomeController(
            IReportService reportService,
            IClaimService claimService,
            IUserService userService,
            ICategoryService categoryService,
            IOutboxMonitor outboxMonitor,
            IAuditLogService auditLog)
        {
            _reportService = reportService;
            _claimService = claimService;
            _userService = userService;
            _categoryService = categoryService;
            _outboxMonitor = outboxMonitor;
            _auditLog = auditLog;
        }

        public async Task<IActionResult> Index()
        {
            DashboardViewModel model = new DashboardViewModel
            {
                Role = User.RoleName(),
                DisplayName = User.DisplayName(),
                Stats = await _reportService.GetStatsAsync()
            };

            if (model.Role == RoleNames.Security)
            {
                var queue = await _claimService.GetPendingQueueAsync(CurrentActor);
                model.Queue = queue.Value ?? new List<ClaimQueueRow>();
                model.RecentFound = await _reportService.GetRecentAsync(4, ItemType.Found);
            }
            else if (model.Role == RoleNames.Administrator)
            {
                model.UserCount = await _userService.CountUsersAsync();
                model.Categories = await _categoryService.GetAllAsync();
                model.Outbox = await _outboxMonitor.GetStatsAsync();
                model.DeniedLast24Hours = await _auditLog.CountAsync(AuditEntryType.AccessDenied, DateTime.UtcNow.AddHours(-24));
                model.RecentAudit = await _auditLog.GetRecentAsync(6);
            }
            else
            {
                model.MyClaims = await _claimService.GetMyClaimsAsync(CurrentUserId);
                model.MyReportCount = (await _reportService.GetMyReportsAsync(CurrentUserId)).Count;
                model.RecentFound = await _reportService.GetRecentAsync(8, ItemType.Found);
                model.RecentLost = await _reportService.GetRecentAsync(4, ItemType.Lost);
            }

            return View(model);
        }

        // Friendly page for 400, 401, 403, 404, 409, 413 and 500 (UseStatusCodePagesWithReExecute).
        // The status page is re-executed with the original HTTP method, so a refused POST must not
        // fail again on the antiforgery check (that would turn a 401 into a 400).
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [Route("status/{code:int}")]
        public IActionResult Status(int code)
        {
            StatusViewModel model = new StatusViewModel
            {
                Code = code,
                Message = HttpContext.Items["StatusMessage"] as string,
                OriginalPath = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath
            };

            Response.StatusCode = code;
            return View(model);
        }

        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Status", new StatusViewModel
            {
                Code = 500,
                Message = "Something went wrong on the server and nothing was saved. Please try again.",
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }

    public class DashboardViewModel
    {
        public string Role { get; set; } = RoleNames.Student;

        public string DisplayName { get; set; } = "";

        public ReportStats Stats { get; set; } = new ReportStats(0, 0, 0, 0, 0, 0);

        public List<ItemCard> RecentFound { get; set; } = new();

        public List<ItemCard> RecentLost { get; set; } = new();

        public List<MyClaimRow> MyClaims { get; set; } = new();

        public int MyReportCount { get; set; }

        public List<ClaimQueueRow> Queue { get; set; } = new();

        public int UserCount { get; set; }

        public List<CategoryView> Categories { get; set; } = new();

        public OutboxStats Outbox { get; set; } = new OutboxStats(0, 0, 0, null);

        public int DeniedLast24Hours { get; set; }

        public List<AuditLogEntryView> RecentAudit { get; set; } = new();
    }

    public class StatusViewModel
    {
        public int Code { get; set; }

        public string? Message { get; set; }

        public string? OriginalPath { get; set; }

        public string? RequestId { get; set; }
    }
}
