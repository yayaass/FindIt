using Microsoft.AspNetCore.Identity;

namespace FindIt.Persistence.Entities
{
    public class ApplicationUser : IdentityUser
    {
        public string DisplayName { get; set; }

        public bool IsActive { get; set; }
    }
}