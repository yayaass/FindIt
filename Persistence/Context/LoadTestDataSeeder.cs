using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FindIt.Persistence.Context
{
    // Generates many reports for the QAS3 load test (task S5).
    // Run:  dotnet run -- --seed-load 10000     (and later 40000 more to reach 50,000)
    public static class LoadTestDataSeeder
    {
        // A word that exists only in private details. QAS2 checks that searching for it returns nothing.
        public const string PrivateOnlyMarker = "zebracode";

        private static readonly string[] Colors = { "black", "white", "red", "blue", "green", "grey", "brown", "silver", "pink", "navy" };
        private static readonly string[] Things = { "phone", "wallet", "key ring", "student card", "laptop", "backpack", "umbrella", "water bottle", "headphones", "calculator", "jacket", "notebook", "charger", "watch", "glasses case" };
        private static readonly string[] Places = { "Main Library", "Cafeteria", "Lecture Hall 1", "Lecture Hall 3", "Building C", "Engineering lab 204", "Gym entrance", "Parking lot B", "Gate 2 bus stop", "Student Activities Center", "Dormitory block A", "Mosque", "Admissions office", "Computer lab 3", "Main gate" };

        public static async Task SeedAsync(IServiceProvider services, int count)
        {
            var context = services.GetRequiredService<FindItDbContext>();
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("FindIt.LoadTestDataSeeder");

            ApplicationUser reporter = await userManager.FindByEmailAsync("student@findit.test")
                ?? throw new InvalidOperationException("Run the application once first so the demo accounts exist.");
            ApplicationUser security = await userManager.FindByEmailAsync("security@findit.test")
                ?? throw new InvalidOperationException("Run the application once first so the demo accounts exist.");

            List<int> categoryIds = await context.Categories.Select(c => c.Id).ToListAsync();
            Random random = new Random(4203);
            DateTime today = DateTime.UtcNow.Date;

            context.ChangeTracker.AutoDetectChangesEnabled = false;

            const int batchSize = 2000;
            int created = 0;

            while (created < count)
            {
                int thisBatch = Math.Min(batchSize, count - created);

                for (int i = 0; i < thisBatch; i++)
                {
                    bool found = random.Next(2) == 0;
                    string color = Colors[random.Next(Colors.Length)];
                    string thing = Things[random.Next(Things.Length)];

                    Item item = new Item
                    {
                        Type = found ? ItemType.Found : ItemType.Lost,
                        CategoryId = categoryIds[random.Next(categoryIds.Count)],
                        Description = $"{char.ToUpper(color[0])}{color[1..]} {thing} (load test {created + i + 1})",
                        Location = Places[random.Next(Places.Length)],
                        EventDate = today.AddDays(-random.Next(0, 365)),
                        Status = random.Next(10) == 0 ? ItemStatus.Returned : ItemStatus.Open,
                        ReportedById = reporter.Id,
                        CreatedAt = DateTime.UtcNow
                    };

                    if (found)
                    {
                        item.PrivateDetails = new ItemPrivateDetails
                        {
                            Contents = $"Private contents {PrivateOnlyMarker}{random.Next(1000, 9999)}",
                            DistinguishingMarks = $"Secret mark {PrivateOnlyMarker}",
                            RecordedById = security.Id,
                            RecordedAt = DateTime.UtcNow
                        };
                    }

                    context.Items.Add(item);
                }

                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();

                created += thisBatch;
                logger.LogInformation("Load test data: {Created}/{Count} reports created", created, count);
            }

            int total = await context.Items.CountAsync();
            logger.LogInformation("Done. The database now holds {Total} reports.", total);
        }
    }
}
