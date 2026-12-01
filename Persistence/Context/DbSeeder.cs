using FindIt.Persistence.Entities;
using FindIt.Persistence.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FindIt.Persistence.Context
{
    // Creates the database, the roles, the demo accounts, the starter categories and
    // (when Seed:DemoData is true) a small set of demo reports and claims.
    public static class DbSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var context = services.GetRequiredService<FindItDbContext>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var configuration = services.GetRequiredService<IConfiguration>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("FindIt.DbSeeder");

            await CreateDatabaseAsync(context, logger);

            // 1. The three roles
            foreach (string roleName in RoleNames.All)
            {
                if (await roleManager.RoleExistsAsync(roleName) == false)
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // 2. The demo accounts (README lists them)
            await CreateUserIfMissing(userManager, "student@findit.test", "Yara Student", "Student@123", RoleNames.Student);
            await CreateUserIfMissing(userManager, "security@findit.test", "Officer Hassan", "Security@123", RoleNames.Security);
            await CreateUserIfMissing(userManager, "admin@findit.test", "Admin Nour", "Admin@123", RoleNames.Administrator);
            await CreateUserIfMissing(userManager, "omar@findit.test", "Omar Student", "Student@123", RoleNames.Student);

            // 3. The starter categories (categories are data, QAS7)
            if (await context.Categories.AnyAsync() == false)
            {
                string[] categoryNames = { "Phone", "Wallet", "Keys", "ID Card", "Laptop", "Bag", "Other" };

                foreach (string categoryName in categoryNames)
                {
                    context.Categories.Add(new Category { Name = categoryName, IsActive = true });
                }

                await context.SaveChangesAsync();
            }

            // 4. Demo reports and claims, so every page has something to show
            bool seedDemo = configuration.GetValue<bool?>("Seed:DemoData") ?? true;

            if (seedDemo && await context.Items.AnyAsync() == false)
            {
                var photoStorage = services.GetRequiredService<IPhotoStorage>();
                await SeedDemoDataAsync(context, userManager, photoStorage, logger);
            }
        }

        private static async Task CreateDatabaseAsync(FindItDbContext context, ILogger logger)
        {
            // The database container can need a few seconds to start (docker compose), so try again.
            const int maxAttempts = 20;

            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (context.Database.IsSqlServer())
                    {
                        await context.Database.MigrateAsync();
                    }
                    else
                    {
                        // Tests and the optional SQLite mode build the schema from the model.
                        await context.Database.EnsureCreatedAsync();
                    }

                    return;
                }
                catch (Exception ex) when (attempt < maxAttempts)
                {
                    logger.LogWarning("Database not ready (attempt {Attempt}/{Max}): {Message}", attempt, maxAttempts, ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(3));
                }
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

            ApplicationUser user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = displayName,
                IsActive = true
            };

            IdentityResult result = await userManager.CreateAsync(user, password);

            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, roleName);
            }
        }

        private static async Task SeedDemoDataAsync(
            FindItDbContext context,
            UserManager<ApplicationUser> userManager,
            IPhotoStorage photoStorage,
            ILogger logger)
        {
            ApplicationUser student = (await userManager.FindByEmailAsync("student@findit.test"))!;
            ApplicationUser omar = (await userManager.FindByEmailAsync("omar@findit.test"))!;
            ApplicationUser security = (await userManager.FindByEmailAsync("security@findit.test"))!;

            Dictionary<string, int> categories = await context.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);
            DateTime now = DateTime.UtcNow;

            Item NewItem(ItemType type, string category, string description, string location, int daysAgo, ApplicationUser reporter, string? photo = null)
            {
                Item item = new Item
                {
                    Type = type,
                    CategoryId = categories[category],
                    Description = description,
                    Location = location,
                    EventDate = now.Date.AddDays(-daysAgo),
                    Status = ItemStatus.Open,
                    ReportedById = reporter.Id,
                    CreatedAt = now.AddDays(-daysAgo).AddHours(-2),
                    PhotoFileName = photo
                };

                context.Items.Add(item);
                return item;
            }

            void Private(Item item, string contents, string marks)
            {
                item.PrivateDetails = new ItemPrivateDetails
                {
                    Contents = contents,
                    DistinguishingMarks = marks,
                    RecordedById = security.Id,
                    RecordedAt = item.CreatedAt.AddHours(1)
                };
            }

            // Found items, with private details recorded by security (FR3)
            Item phone = NewItem(ItemType.Found, "Phone", "Black iPhone in a blue silicone case", "Main Library, 2nd floor study area", 2, security);
            Private(phone, "Lock screen shows a photo of a golden retriever. Battery case is missing.",
                "AAST logo sticker on the back of the case; small crack in the top-left corner of the screen.");

            Item wallet = NewItem(ItemType.Found, "Wallet", "Brown leather wallet", "Cafeteria, near the coffee counter", 1, omar);
            Private(wallet, "Three bank cards and about 250 EGP in cash.", "Initials M.K. embossed on the inside flap.");

            Item keys = NewItem(ItemType.Found, "Keys", "Three keys on a red lanyard", "Parking lot B, next to the gate", 4, security);
            Private(keys, "One Hyundai car key and two door keys.", "Small Eiffel Tower keychain attached to the lanyard.");

            Item laptop = NewItem(ItemType.Found, "Laptop", "Grey 14-inch laptop in a black sleeve", "Lecture Hall 3, Building C", 3, security);
            Private(laptop, "Dell Latitude; serial number ends in 7QX.", "Python sticker and a long scratch on the lid.");

            Item backpack = NewItem(ItemType.Found, "Bag", "Navy blue backpack", "Bus stop at Gate 2", 6, student);
            Private(backpack, "Calculus textbook, a pencil case and a steel water bottle.", "Broken zipper on the front pocket.");

            Item earbuds = NewItem(ItemType.Found, "Other", "White wireless earbuds in a charging case", "Engineering building, lab 204", 1, security);

            Item idCard = NewItem(ItemType.Found, "ID Card", "University ID card in a clear holder", "Gym entrance", 0, security);
            Private(idCard, "Card holder name and student number are visible on the card.", "Holder photo shows a student wearing glasses.");

            // Lost reports by students (FR2)
            NewItem(ItemType.Lost, "Phone", "Samsung Galaxy with a green case", "Student Activities Center", 2, omar);
            NewItem(ItemType.Lost, "Keys", "Single key with a blue rubber cover", "Dormitory block A", 7, student);
            NewItem(ItemType.Lost, "Bag", "Black tote bag with two notebooks", "Library ground floor", 1, student);
            NewItem(ItemType.Lost, "ID Card", "National ID in a clear card holder", "Admissions office", 3, omar);

            // One item that already went through the whole workflow (FR7, FR8)
            Item returned = NewItem(ItemType.Found, "Wallet", "Black card holder", "Main gate security booth", 9, security);
            Private(returned, "Two transport cards and a library card.", "Small tear on the left side.");

            await context.SaveChangesAsync();

            // Claims (FR6). Two students claim the phone, so the review screen has something to compare.
            context.Claims.Add(new Claim
            {
                ItemId = phone.Id,
                ClaimantId = student.Id,
                ProofDescription = "It is my iPhone. The lock screen is my dog Max, a golden retriever, and there is an AAST sticker on the back. The screen has a small crack at the top left.",
                Status = ClaimStatus.Pending,
                CreatedAt = now.AddHours(-20)
            });

            context.Claims.Add(new Claim
            {
                ItemId = phone.Id,
                ClaimantId = omar.Id,
                ProofDescription = "I lost a black iPhone in the library. It has a black case and my wallpaper is a beach photo.",
                Status = ClaimStatus.Pending,
                CreatedAt = now.AddHours(-6)
            });

            context.Claims.Add(new Claim
            {
                ItemId = wallet.Id,
                ClaimantId = student.Id,
                ProofDescription = "Brown wallet with my initials M.K. inside; it has my bank cards and some cash.",
                Status = ClaimStatus.Pending,
                CreatedAt = now.AddHours(-3)
            });

            // Approved, waiting for the owner to come to the office (Mark Returned is the next step)
            laptop.Status = ItemStatus.ClaimApproved;
            Claim laptopClaim = new Claim
            {
                ItemId = laptop.Id,
                ClaimantId = omar.Id,
                ProofDescription = "My Dell Latitude, it has a Python sticker and a scratch on the lid.",
                Status = ClaimStatus.Approved,
                DecisionReason = "Serial number and stickers match the private details. Please bring your student ID.",
                DecidedById = security.Id,
                DecidedAt = now.AddDays(-1),
                CreatedAt = now.AddDays(-2)
            };
            context.Claims.Add(laptopClaim);

            // Completed case
            returned.Status = ItemStatus.Returned;
            Claim returnedClaim = new Claim
            {
                ItemId = returned.Id,
                ClaimantId = student.Id,
                ProofDescription = "Black card holder with two transport cards and my library card; small tear on the left.",
                Status = ClaimStatus.Approved,
                DecisionReason = "Contents and tear match.",
                DecidedById = security.Id,
                DecidedAt = now.AddDays(-8),
                CreatedAt = now.AddDays(-9)
            };
            context.Claims.Add(returnedClaim);

            await context.SaveChangesAsync();

            context.AuditLogEntries.Add(new AuditLogEntry { EntryType = AuditEntryType.ClaimDecided, ActorId = security.Id, ClaimId = laptopClaim.Id, ItemId = laptop.Id, Detail = "Approved: Serial number and stickers match the private details.", CreatedAt = now.AddDays(-1) });
            context.AuditLogEntries.Add(new AuditLogEntry { EntryType = AuditEntryType.ClaimDecided, ActorId = security.Id, ClaimId = returnedClaim.Id, ItemId = returned.Id, Detail = "Approved: Contents and tear match.", CreatedAt = now.AddDays(-8) });
            context.AuditLogEntries.Add(new AuditLogEntry { EntryType = AuditEntryType.ItemReturned, ActorId = security.Id, ClaimId = returnedClaim.Id, ItemId = returned.Id, Detail = "Item handed over after ID check.", CreatedAt = now.AddDays(-7) });

            await context.SaveChangesAsync();

            // Demo photos (optional): SeedData/photos/<name>.png next to the application
            await AttachPhotoAsync(context, photoStorage, phone, "phone", logger);
            await AttachPhotoAsync(context, photoStorage, wallet, "wallet", logger);
            await AttachPhotoAsync(context, photoStorage, keys, "keys", logger);
            await AttachPhotoAsync(context, photoStorage, laptop, "laptop", logger);
            await AttachPhotoAsync(context, photoStorage, backpack, "backpack", logger);
            await AttachPhotoAsync(context, photoStorage, earbuds, "earbuds", logger);
            await AttachPhotoAsync(context, photoStorage, idCard, "idcard", logger);

            await context.SaveChangesAsync();
        }

        private static async Task AttachPhotoAsync(FindItDbContext context, IPhotoStorage photoStorage, Item item, string name, ILogger logger)
        {
            string source = Path.Combine(AppContext.BaseDirectory, "SeedData", "photos", name + ".png");

            if (File.Exists(source) == false)
            {
                return;
            }

            try
            {
                item.PhotoFileName = await photoStorage.ImportAsync(item.Id, source);
            }
            catch (Exception ex)
            {
                logger.LogWarning("Demo photo {Name} was not copied: {Message}", name, ex.Message);
            }
        }
    }
}
