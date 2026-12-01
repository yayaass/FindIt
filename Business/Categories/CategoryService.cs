using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Business.Categories
{
    public class CategoryService : ICategoryService
    {
        private const int MaxNameLength = 100;

        private readonly FindItDbContext _context;
        private readonly IAuditLogService _auditLog;

        public CategoryService(FindItDbContext context, IAuditLogService auditLog)
        {
            _context = context;
            _auditLog = auditLog;
        }

        public Task<List<CategoryView>> GetAllAsync()
        {
            return _context.Categories
                .AsNoTracking()
                .OrderByDescending(c => c.IsActive)
                .ThenBy(c => c.Name)
                .Select(c => new CategoryView(c.Id, c.Name, c.IsActive, c.Items.Count))
                .ToListAsync();
        }

        public Task<List<CategoryOption>> GetActiveAsync()
        {
            return _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOption(c.Id, c.Name, c.IsActive))
                .ToListAsync();
        }

        public Task<List<CategoryOption>> GetAllOptionsAsync()
        {
            return _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new CategoryOption(c.Id, c.Name, c.IsActive))
                .ToListAsync();
        }

        public Task<bool> IsActiveAsync(int categoryId)
        {
            return _context.Categories.AnyAsync(c => c.Id == categoryId && c.IsActive);
        }

        public async Task<ServiceResult> AddAsync(string name, Actor actor)
        {
            if (actor.IsAdministrator == false)
            {
                return ServiceResult.Forbidden("Only an administrator can manage categories.");
            }

            string? error = ValidateName(name);
            if (error != null)
            {
                return ServiceResult.Invalid(error);
            }

            string clean = name.Trim();

            if (await _context.Categories.AnyAsync(c => c.Name == clean))
            {
                return ServiceResult.Conflict($"A category named \"{clean}\" already exists.");
            }

            _context.Categories.Add(new Category { Name = clean, IsActive = true });
            _auditLog.Record(AuditEntryType.CategoryChanged, actor.UserId, $"Category \"{clean}\" added.");
            await _context.SaveChangesAsync();

            return ServiceResult.Ok($"Category \"{clean}\" is now available in the report form and search.");
        }

        public async Task<ServiceResult> RenameAsync(int categoryId, string name, Actor actor)
        {
            if (actor.IsAdministrator == false)
            {
                return ServiceResult.Forbidden("Only an administrator can manage categories.");
            }

            string? error = ValidateName(name);
            if (error != null)
            {
                return ServiceResult.Invalid(error);
            }

            Category? category = await _context.Categories.FindAsync(categoryId);

            if (category == null)
            {
                return ServiceResult.NotFound("Category not found.");
            }

            string clean = name.Trim();

            if (await _context.Categories.AnyAsync(c => c.Name == clean && c.Id != categoryId))
            {
                return ServiceResult.Conflict($"A category named \"{clean}\" already exists.");
            }

            string oldName = category.Name;
            category.Name = clean;
            _auditLog.Record(AuditEntryType.CategoryChanged, actor.UserId, $"Category \"{oldName}\" renamed to \"{clean}\".");
            await _context.SaveChangesAsync();

            return ServiceResult.Ok($"Renamed \"{oldName}\" to \"{clean}\".");
        }

        public async Task<ServiceResult> SetActiveAsync(int categoryId, bool isActive, Actor actor)
        {
            if (actor.IsAdministrator == false)
            {
                return ServiceResult.Forbidden("Only an administrator can manage categories.");
            }

            Category? category = await _context.Categories.FindAsync(categoryId);

            if (category == null)
            {
                return ServiceResult.NotFound("Category not found.");
            }

            // Disabled, never deleted: old reports keep their category and stay searchable (B5, QAS7).
            category.IsActive = isActive;
            _auditLog.Record(AuditEntryType.CategoryChanged, actor.UserId, $"Category \"{category.Name}\" {(isActive ? "enabled" : "disabled")}.");
            await _context.SaveChangesAsync();

            return ServiceResult.Ok(isActive
                ? $"\"{category.Name}\" is enabled again."
                : $"\"{category.Name}\" is disabled. Existing reports stay searchable.");
        }

        private static string? ValidateName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Please enter a category name.";
            }

            if (name.Trim().Length > MaxNameLength)
            {
                return $"The name can have at most {MaxNameLength} characters.";
            }

            return null;
        }
    }
}
