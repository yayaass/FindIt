using FindIt.Persistence.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Persistence.Context
{
    public class FindItDbContext : IdentityDbContext<ApplicationUser>
    {
        public FindItDbContext(DbContextOptions<FindItDbContext> options)
            : base(options)
        {
        }

        public DbSet<Category> Categories { get; set; }

        public DbSet<Item> Items { get; set; }

        public DbSet<ItemPrivateDetails> ItemPrivateDetails { get; set; }

        public DbSet<Claim> Claims { get; set; }

        public DbSet<AuditLogEntry> AuditLogEntries { get; set; }

        public DbSet<OutboxEvent> OutboxEvents { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(FindItDbContext).Assembly);
        }
    }
}