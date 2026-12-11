using FindIt.Business.Common;

namespace FindIt.Business.Identity
{
    public interface IUserService
    {
        Task<bool> LoginAsync(string email, string password, bool rememberMe);

        // Returns a list of error messages. An empty list means success.
        Task<List<string>> RegisterStudentAsync(string email, string displayName, string password);

        Task LogoutAsync();

        // FR10: administrator manages accounts and roles
        Task<List<UserRow>> GetUsersAsync(string? search);

        Task<ServiceResult> SetRoleAsync(string userId, string role, Actor actor);

        Task<ServiceResult> SetActiveAsync(string userId, bool isActive, Actor actor);

        Task<int> CountUsersAsync();
    }

    public record UserRow(string Id, string DisplayName, string Email, string Role, bool IsActive);
}
