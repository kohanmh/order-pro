using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountReservationEntryConfiguration : IEntityTypeConfiguration<DiscountReservationEntry>
{
    public void Configure(EntityTypeBuilder<DiscountReservationEntry> builder)
    {
        builder.ToTable("DiscountReservationEntries");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
