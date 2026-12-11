using FindIt.Business.Common;

namespace FindIt.Business.Categories
{
    // CategoryService (M2): categories are data, so an administrator changes them with no code change (QAS7).
    public interface ICategoryService
    {
        Task<List<CategoryView>> GetAllAsync();

        // For the report form: active categories only.
        Task<List<CategoryOption>> GetActiveAsync();

        // For the search filters: every category, so reports in a disabled category stay searchable (QAS7).
        Task<List<CategoryOption>> GetAllOptionsAsync();

        Task<bool> IsActiveAsync(int categoryId);

        Task<ServiceResult> AddAsync(string name, Actor actor);

        Task<ServiceResult> RenameAsync(int categoryId, string name, Actor actor);

        Task<ServiceResult> SetActiveAsync(int categoryId, bool isActive, Actor actor);
    }

    public record CategoryView(int Id, string Name, bool IsActive, int ItemCount);

    public record CategoryOption(int Id, string Name, bool IsActive);
}
