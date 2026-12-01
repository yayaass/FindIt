using System.Security.Claims;
using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Persistence.Entities;

namespace FindIt.Presentation.Filters
{
    // Builds the Actor for the business layer from the signed-in account (never from the request).
    public static class UserExtensions
    {
        public static string UserId(this ClaimsPrincipal user)
        {
            return user.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        }

        public static string RoleName(this ClaimsPrincipal user)
        {
            foreach (string role in RoleNames.All)
            {
                if (user.IsInRole(role))
                {
                    return role;
                }
            }

            return "none";
        }

        public static string DisplayName(this ClaimsPrincipal user)
        {
            return user.FindFirstValue(FindItClaimsPrincipalFactory.DisplayNameClaim)
                   ?? user.Identity?.Name
                   ?? "User";
        }

        public static Actor ToActor(this ClaimsPrincipal user)
        {
            return new Actor(user.UserId(), user.RoleName());
        }
    }
}
