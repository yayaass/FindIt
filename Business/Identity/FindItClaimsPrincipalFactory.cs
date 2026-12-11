using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FindIt.Business.Identity
{
    // Adds the display name to the sign-in cookie, so pages can greet the user without a database call.
    public class FindItClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
    {
        public const string DisplayNameClaim = "findit:display_name";

        public FindItClaimsPrincipalFactory(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IOptions<IdentityOptions> options)
            : base(userManager, roleManager, options)
        {
        }

        protected override async Task<System.Security.Claims.ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
        {
            System.Security.Claims.ClaimsIdentity identity = await base.GenerateClaimsAsync(user);
            identity.AddClaim(new System.Security.Claims.Claim(DisplayNameClaim, user.DisplayName ?? user.Email ?? "User"));
            return identity;
        }
    }
}
