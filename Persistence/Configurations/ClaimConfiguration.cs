using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FindIt.Persistence.Configurations
{
    public class ClaimConfiguration : IEntityTypeConfiguration<Claim>
    {
        public void Configure(EntityTypeBuilder<Claim> builder)
        {
            builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(c => c.ProofDescription).IsRequired().HasMaxLength(1000);
            builder.Property(c => c.DecisionReason).HasMaxLength(1000);

            builder.HasOne(c => c.Item)
                .WithMany(i => i.Claims)
                .HasForeignKey(c => c.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(c => c.Claimant)
                .WithMany()
                .HasForeignKey(c => c.ClaimantId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(c => c.DecidedBy)
                .WithMany()
                .HasForeignKey(c => c.DecidedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(c => c.ItemId);
        }
    }
}