using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Persistence.Context
{
    public static class DbSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var context = services.GetRequiredService<FindItDbContext>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

            // Creates the database and applies the migrations if they are missing
            await context.Database.MigrateAsync();

            // 1. The three roles
            string[] roleNames = { "Student", "Security", "Administrator" };

            foreach (string roleName in roleNames)
            {
                bool roleExists = await roleManager.RoleExistsAsync(roleName);

                if (roleExists == false)
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // 2. The three demo accounts
            await CreateUserIfMissing(userManager, "student@findit.test", "Demo Student", "Student@123", "Student");
            await CreateUserIfMissing(userManager, "security@findit.test", "Demo Security", "Security@123", "Security");
            await CreateUserIfMissing(userManager, "admin@findit.test", "Demo Admin", "Admin@123", "Administrator");

            // 3. The starter categories
            bool anyCategory = await context.Categories.AnyAsync();

            if (anyCategory == false)
            {
                string[] categoryNames = { "Phone", "Wallet", "Keys", "ID Card", "Laptop", "Bag", "Other" };

                foreach (string categoryName in categoryNames)
                {
                    Category category = new Category();
                    category.Name = categoryName;
                    category.IsActive = true;

                    context.Categories.Add(category);
                }

                await context.SaveChangesAsync();
            }
        }

        private static async Task CreateUserIfMissing(
            UserManager<ApplicationUser> userManager,
            string email,
            string displayName,
            string password,
            string roleName)
        {
            ApplicationUser? existingUser = await userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                return;
            }

            ApplicationUser user = new ApplicationUser();
            user.UserName = email;
            user.Email = email;
            user.EmailConfirmed = true;
            user.DisplayName = displayName;
            user.IsActive = true;

            IdentityResult result = await userManager.CreateAsync(user, password);

            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, roleName);
            }
        }
    }
}