using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FindIt.Persistence.Configurations
{
    public class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEvent>
    {
        public void Configure(EntityTypeBuilder<OutboxEvent> builder)
        {
            builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(30);
            builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(o => o.Recipient).IsRequired().HasMaxLength(256);

            builder.HasOne(o => o.Claim)
                .WithMany()
                .HasForeignKey(o => o.ClaimId)
                .OnDelete(DeleteBehavior.Restrict);

            // Unique message id: a repeated send creates no second email (QAS5)
            builder.HasIndex(o => o.MessageId).IsUnique();

            // The worker finds due events quickly
            builder.HasIndex(o => new { o.Status, o.NextAttemptAt });
        }
    }
}