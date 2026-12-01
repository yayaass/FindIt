using FindIt.Business.Categories;
using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Persistence.Entities;
using FindIt.Presentation.Filters;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Admin
{
    // AdminController (M2): admin pages for users, roles and categories (FR10, QAS7),
    // plus the read-only System page for the security log and the email outbox (ADR-009).
    [Authorize(Policy = Policies.AdminOnly)]
    public class AdminController : FindItController
    {
        private readonly IUserService _userService;
        private readonly ICategoryService _categoryService;
        private readonly IOutboxMonitor _outboxMonitor;
        private readonly IAuditLogService _auditLog;

        public AdminController(
            IUserService userService,
            ICategoryService categoryService,
            IOutboxMonitor outboxMonitor,
            IAuditLogService auditLog)
        {
            _userService = userService;
            _categoryService = categoryService;
            _outboxMonitor = outboxMonitor;
            _auditLog = auditLog;
        }

        [HttpGet("admin/users")]
        public async Task<IActionResult> Users(string? q)
        {
            ViewData["Query"] = q;
            return View(await _userService.GetUsersAsync(q));
        }

        [HttpPost("admin/users/{id}/role")]
        public async Task<IActionResult> SetRole(string id, string role)
        {
            ServiceResult result = await _userService.SetRoleAsync(id, role, CurrentActor);
            return AfterChange(result, "/admin/users");
        }

        [HttpPost("admin/users/{id}/active")]
        public async Task<IActionResult> SetUserActive(string id, bool isActive)
        {
            ServiceResult result = await _userService.SetActiveAsync(id, isActive, CurrentActor);
            return AfterChange(result, "/admin/users");
        }

        [HttpGet("admin/categories")]
        public async Task<IActionResult> Categories()
        {
            return View(await _categoryService.GetAllAsync());
        }

        [HttpPost("admin/categories")]
        public async Task<IActionResult> AddCategory(string name)
        {
            ServiceResult result = await _categoryService.AddAsync(name, CurrentActor);
            return AfterChange(result, "/admin/categories");
        }

        [HttpPost("admin/categories/{id:int}/rename")]
        public async Task<IActionResult> RenameCategory(int id, string name)
        {
            ServiceResult result = await _categoryService.RenameAsync(id, name, CurrentActor);
            return AfterChange(result, "/admin/categories");
        }

        [HttpPost("admin/categories/{id:int}/active")]
        public async Task<IActionResult> SetCategoryActive(int id, bool isActive)
        {
            ServiceResult result = await _categoryService.SetActiveAsync(id, isActive, CurrentActor);
            return AfterChange(result, "/admin/categories");
        }

        [HttpGet("admin/system")]
        [ActionName("System")]
        public async Task<IActionResult> SystemPage()
        {
            SystemViewModel model = new SystemViewModel
            {
                Outbox = await _outboxMonitor.GetStatsAsync(),
                RecentEvents = await _outboxMonitor.GetRecentAsync(15),
                SecurityLog = await _auditLog.GetRecentAsync(15, AuditEntryType.AccessDenied),
                History = await _auditLog.GetRecentAsync(15),
                DeniedLast24Hours = await _auditLog.CountAsync(AuditEntryType.AccessDenied, DateTime.UtcNow.AddHours(-24)),
                OutageAllowed = _outboxMonitor.OutageSimulationAllowed,
                OutageOn = _outboxMonitor.OutageSimulated,
                EmailMode = _outboxMonitor.EmailMode
            };

            return View(model);
        }

        [HttpPost("admin/system/outage")]
        public IActionResult SetOutage(bool on)
        {
            if (_outboxMonitor.OutageSimulationAllowed == false)
            {
                return Failure(ServiceResult.Forbidden("Outage simulation is switched off in the settings."));
            }

            _outboxMonitor.SetOutage(on);
            Toast(on
                ? "Email outage simulated: every send now fails. Decide a claim to see QAS5."
                : "Email service restored. Pending emails will be delivered on the next retry.", on ? "warning" : "success");

            return SeeOther("/admin/system");
        }

        [HttpPost("admin/system/retry")]
        public async Task<IActionResult> RetryNow()
        {
            int count = await _outboxMonitor.RetryNowAsync();
            Toast($"{count} pending email(s) will be tried again within a few seconds.");
            return SeeOther("/admin/system");
        }

        private IActionResult AfterChange(ServiceResult result, string backUrl)
        {
            if (result.Succeeded)
            {
                Toast(result.Message);
            }
            else if (result.Status == ResultStatus.Invalid || result.Status == ResultStatus.Conflict)
            {
                Toast(result.Message, "error");
            }
            else
            {
                return Failure(result);
            }

            return SeeOther(backUrl);
        }
    }

    public class SystemViewModel
    {
        public OutboxStats Outbox { get; set; } = new OutboxStats(0, 0, 0, null);

        public List<OutboxEventRow> RecentEvents { get; set; } = new();

        public List<AuditLogEntryView> SecurityLog { get; set; } = new();

        public List<AuditLogEntryView> History { get; set; } = new();

        public int DeniedLast24Hours { get; set; }

        public bool OutageAllowed { get; set; }

        public bool OutageOn { get; set; }

        public string EmailMode { get; set; } = "Fake";
    }
}
