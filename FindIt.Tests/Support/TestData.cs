using FindIt.Business.Categories;
using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Business.Identity;
using FindIt.Business.Notifications;
using FindIt.Business.Reports;
using FindIt.Business.Search;
using FindIt.Persistence.Context;
using FindIt.Persistence.Entities;

namespace FindIt.Tests.Support
{
    // Users, categories, items and claims for the unit tests.
    public sealed class TestData
    {
        public const string PrivateContents = "Lock screen shows a zebracode golden retriever";
        public const string PrivateMarks = "Secret zebracode sticker under the battery";

        public ApplicationUser Student { get; private set; } = null!;
        public ApplicationUser Student2 { get; private set; } = null!;
        public ApplicationUser Officer { get; private set; } = null!;
        public ApplicationUser Admin { get; private set; } = null!;
        public int PhoneCategoryId { get; private set; }
        public int DisabledCategoryId { get; private set; }
        public int FoundItemId { get; private set; }
        public int LostItemId { get; private set; }

        public Actor StudentActor => new Actor(Student.Id, RoleNames.Student);
        public Actor Student2Actor => new Actor(Student2.Id, RoleNames.Student);
        public Actor OfficerActor => new Actor(Officer.Id, RoleNames.Security);
        public Actor AdminActor => new Actor(Admin.Id, RoleNames.Administrator);

        public static TestData Seed(FindItDbContext context)
        {
            TestData data = new TestData();

            data.Student = User("student@test", "Sara Student");
            data.Student2 = User("omar@test", "Omar Student");
            data.Officer = User("officer@test", "Officer Ali");
            data.Admin = User("admin@test", "Admin Mona");
            context.Users.AddRange(data.Student, data.Student2, data.Officer, data.Admin);

            Category phone = new Category { Name = "Phone", IsActive = true };
            Category old = new Category { Name = "Umbrella", IsActive = false };
            context.Categories.AddRange(phone, old);
            context.SaveChanges();

            data.PhoneCategoryId = phone.Id;
            data.DisabledCategoryId = old.Id;

            Item found = new Item
            {
                Type = ItemType.Found,
                CategoryId = phone.Id,
                Description = "Black phone in a blue case",
                Location = "Main Library",
                EventDate = DateTime.UtcNow.Date.AddDays(-2),
                Status = ItemStatus.Open,
                ReportedById = data.Officer.Id,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
                PrivateDetails = new ItemPrivateDetails
                {
                    Contents = PrivateContents,
                    DistinguishingMarks = PrivateMarks,
                    RecordedById = data.Officer.Id,
                    RecordedAt = DateTime.UtcNow.AddDays(-2)
                }
            };

            Item lost = new Item
            {
                Type = ItemType.Lost,
                CategoryId = phone.Id,
                Description = "Green Samsung phone",
                Location = "Cafeteria",
                EventDate = DateTime.UtcNow.Date.AddDays(-1),
                Status = ItemStatus.Open,
                ReportedById = data.Student.Id,
                CreatedAt = DateTime.UtcNow.AddDays(-1)
            };

            Item umbrellaReport = new Item
            {
                Type = ItemType.Found,
                CategoryId = old.Id,
                Description = "Red umbrella",
                Location = "Gate 2",
                EventDate = DateTime.UtcNow.Date.AddDays(-30),
                Status = ItemStatus.Open,
                ReportedById = data.Student2.Id,
                CreatedAt = DateTime.UtcNow.AddDays(-30)
            };

            context.Items.AddRange(found, lost, umbrellaReport);
            context.SaveChanges();

            data.FoundItemId = found.Id;
            data.LostItemId = lost.Id;
            return data;
        }

        // A new found item with one pending claim (used by the fault-injection runs).
        public (int ItemId, int ClaimId) NewPendingClaim(FindItDbContext context, int run)
        {
            Item item = new Item
            {
                Type = ItemType.Found,
                CategoryId = PhoneCategoryId,
                Description = $"Fault injection item {run}",
                Location = "Lab",
                EventDate = DateTime.UtcNow.Date,
                Status = ItemStatus.Open,
                ReportedById = Officer.Id,
                CreatedAt = DateTime.UtcNow
            };
            context.Items.Add(item);
            context.SaveChanges();

            Claim claim = new Claim
            {
                ItemId = item.Id,
                ClaimantId = Student.Id,
                ProofDescription = "It is mine, it has a zebra sticker.",
                Status = ClaimStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };
            context.Claims.Add(claim);
            context.SaveChanges();

            return (item.Id, claim.Id);
        }

        private static ApplicationUser User(string email, string name) => new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            DisplayName = name,
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString()
        };
    }

    // The business services wired the same way as in Program.cs, on one DbContext (one unit of work).
    public sealed class Services
    {
        public Services(FindItDbContext context, TimeProvider? clock = null, INotificationService? notifications = null, FakePhotoStorage? photos = null)
        {
            Clock = clock ?? TimeProvider.System;
            Context = context;
            Photos = photos ?? new FakePhotoStorage();
            AuditLog = new AuditLogService(context, Clock);
            Categories = new CategoryService(context, AuditLog);
            Reports = new ReportService(context, Photos, Categories, AuditLog, Clock);
            Search = new SearchService(context);
            Notifications = notifications ?? new NotificationService(context, Clock);
            Claims = new ClaimService(context, Reports, AuditLog, Notifications, Clock);
        }

        public TimeProvider Clock { get; }
        public FindItDbContext Context { get; }
        public FakePhotoStorage Photos { get; }
        public AuditLogService AuditLog { get; }
        public CategoryService Categories { get; }
        public ReportService Reports { get; }
        public SearchService Search { get; }
        public INotificationService Notifications { get; }
        public ClaimService Claims { get; }
    }
}
