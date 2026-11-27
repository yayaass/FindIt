using FindIt.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FindIt.Persistence.Configurations
{
    public class ItemPrivateDetailsConfiguration : IEntityTypeConfiguration<ItemPrivateDetails>
    {
        public void Configure(EntityTypeBuilder<ItemPrivateDetails> builder)
        {
            builder.HasKey(p => p.ItemId);

            builder.Property(p => p.Contents).IsRequired().HasMaxLength(1000);
            builder.Property(p => p.DistinguishingMarks).IsRequired().HasMaxLength(1000);

            builder.HasOne(p => p.Item)
                .WithOne(i => i.PrivateDetails)
                .HasForeignKey<ItemPrivateDetails>(p => p.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(p => p.RecordedBy)
                .WithMany()
                .HasForeignKey(p => p.RecordedById)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}