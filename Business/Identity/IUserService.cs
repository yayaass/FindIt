namespace FindIt.Business.Identity
{
    public interface IUserService
    {
        Task<bool> LoginAsync(string email, string password, bool rememberMe);

        // Returns a list of error messages. An empty list means success.
        Task<List<string>> RegisterStudentAsync(string email, string displayName, string password);

        Task LogoutAsync();
    }
}