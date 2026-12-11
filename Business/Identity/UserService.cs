using FindIt.Business.Common;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Identity
{
    // UserService (M2): accounts and roles with ASP.NET Core Identity (FR1, FR10, ADR-002).
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly FindItDbContext _context;
        private readonly IAuditLogService _auditLog;

        public UserService(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            FindItDbContext context,
            IAuditLogService auditLog)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _auditLog = auditLog;
        }

        public async Task<bool> LoginAsync(string email, string password, bool rememberMe)
        {
            ApplicationUser? user = await _userManager.FindByEmailAsync(email);

            if (user == null || user.IsActive == false)
            {
                return false;
            }

            var result = await _signInManager.PasswordSignInAsync(
                user.UserName!, password, rememberMe, lockoutOnFailure: false);

            return result.Succeeded;
        }

        public async Task<List<string>> RegisterStudentAsync(string email, string displayName, string password)
        {
            List<string> errors = new List<string>();

            ApplicationUser user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName,
                IsActive = true
            };

            IdentityResult createResult = await _userManager.CreateAsync(user, password);

            if (createResult.Succeeded == false)
            {
                foreach (IdentityError error in createResult.Errors)
                {
                    errors.Add(error.Description);
                }

                return errors;
            }

            // Self-registration always creates a Student (ADR-002)
            await _userManager.AddToRoleAsync(user, RoleNames.Student);
            await _signInManager.SignInAsync(user, isPersistent: false);

            return errors;
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }

        public async Task<List<UserRow>> GetUsersAsync(string? search)
        {
            IQueryable<ApplicationUser> users = _context.Users.AsNoTracking();

            if (string.IsNullOrWhiteSpace(search) == false)
            {
                string term = search.Trim();
                users = users.Where(u => u.DisplayName.Contains(term) || (u.Email != null && u.Email.Contains(term)));
            }

            // One role per user (data view). The join reads the Identity tables.
            var rows = await (
                from u in users
                join ur in _context.UserRoles on u.Id equals ur.UserId into userRoles
                from ur in userRoles.DefaultIfEmpty()
                join r in _context.Roles on ur.RoleId equals r.Id into roles
                from r in roles.DefaultIfEmpty()
                orderby u.DisplayName
                select new { u.Id, u.DisplayName, u.Email, RoleName = r != null ? r.Name : null, u.IsActive })
                .ToListAsync();

            return rows
                .GroupBy(r => r.Id)
                .Select(g => g.First())
                .Select(r => new UserRow(r.Id, r.DisplayName, r.Email ?? "", r.RoleName ?? "-", r.IsActive))
                .ToList();
        }

        public async Task<ServiceResult> SetRoleAsync(string userId, string role, Actor actor)
        {
            if (actor.IsAdministrator == false)
            {
                return ServiceResult.Forbidden("Only an administrator can change roles.");
            }

            if (RoleNames.All.Contains(role) == false)
            {
                return ServiceResult.Invalid("Unknown role.");
            }

            if (userId == actor.UserId)
            {
                return ServiceResult.Invalid("You cannot change your own role.");
            }

            ApplicationUser? user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                return ServiceResult.NotFound("User not found.");
            }

            IList<string> currentRoles = await _userManager.GetRolesAsync(user);

            if (currentRoles.Count == 1 && currentRoles[0] == role)
            {
                return ServiceResult.Ok($"{user.DisplayName} is already {role}.");
            }

            await _userManager.RemoveFromRolesAsync(user, currentRoles);
            await _userManager.AddToRoleAsync(user, role);

            // The user's cookie is refreshed with the new role at the next validation (ADR-002).
            await _userManager.UpdateSecurityStampAsync(user);

            _auditLog.Record(AuditEntryType.UserChanged, actor.UserId, $"Role of {user.Email} changed to {role}.");
            await _context.SaveChangesAsync();

            return ServiceResult.Ok($"{user.DisplayName} is now {role}.");
        }

        public async Task<ServiceResult> SetActiveAsync(string userId, bool isActive, Actor actor)
        {
            if (actor.IsAdministrator == false)
            {
                return ServiceResult.Forbidden("Only an administrator can disable accounts.");
            }

            if (userId == actor.UserId)
            {
                return ServiceResult.Invalid("You cannot disable your own account.");
            }

            ApplicationUser? user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                return ServiceResult.NotFound("User not found.");
            }

            user.IsActive = isActive;
            await _userManager.UpdateAsync(user);
            await _userManager.UpdateSecurityStampAsync(user);

            _auditLog.Record(AuditEntryType.UserChanged, actor.UserId, $"Account {user.Email} {(isActive ? "enabled" : "disabled")}.");
            await _context.SaveChangesAsync();

            return ServiceResult.Ok($"{user.DisplayName} was {(isActive ? "enabled" : "disabled")}.");
        }

        public Task<int> CountUsersAsync()
        {
            return _context.Users.CountAsync();
        }
    }
}
