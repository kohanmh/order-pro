using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountTierGiftOptionConfiguration : IEntityTypeConfiguration<DiscountTierGiftOption>
{
    public void Configure(EntityTypeBuilder<DiscountTierGiftOption> builder)
    {
        builder.ToTable("DiscountTierGiftOptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.HasMany(x => x.Items)
            .WithOne(x => x.Option)
            .HasForeignKey(x => x.OptionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Items).HasField("_items");
    }
}
