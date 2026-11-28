using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity;

namespace FindIt.Business.Identity
{
    public class UserService : IUserService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public UserService(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public async Task<bool> LoginAsync(string email, string password, bool rememberMe)
        {
            ApplicationUser? user = await _userManager.FindByEmailAsync(email);

            if (user == null || user.IsActive == false)
            {
                return false;
            }

            var result = await _signInManager.PasswordSignInAsync(
                user.UserName, password, rememberMe, lockoutOnFailure: false);

            return result.Succeeded;
        }

        public async Task<List<string>> RegisterStudentAsync(string email, string displayName, string password)
        {
            List<string> errors = new List<string>();

            ApplicationUser user = new ApplicationUser();
            user.UserName = email;
            user.Email = email;
            user.EmailConfirmed = true;
            user.DisplayName = displayName;
            user.IsActive = true;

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
            await _userManager.AddToRoleAsync(user, "Student");
            await _signInManager.SignInAsync(user, isPersistent: false);

            return errors;
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }
    }
}