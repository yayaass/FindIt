using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FindIt.Persistence.Configurations
{
    public class ItemConfiguration : IEntityTypeConfiguration<Item>
    {
        public void Configure(EntityTypeBuilder<Item> builder)
        {
            builder.Property(i => i.Type).HasConversion<string>().HasMaxLength(20);
            builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            builder.Property(i => i.Description).IsRequired().HasMaxLength(1000);
            builder.Property(i => i.Location).IsRequired().HasMaxLength(200);
            builder.Property(i => i.PhotoFileName).HasMaxLength(260);

            builder.HasOne(i => i.Category)
                .WithMany(c => c.Items)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(i => i.ReportedBy)
                .WithMany()
                .HasForeignKey(i => i.ReportedById)
                .OnDelete(DeleteBehavior.Restrict);

            // Indexes for search (ASR4, QAS3)
            builder.HasIndex(i => i.CategoryId);
            builder.HasIndex(i => i.Location);
            builder.HasIndex(i => i.EventDate);
        }
    }
}