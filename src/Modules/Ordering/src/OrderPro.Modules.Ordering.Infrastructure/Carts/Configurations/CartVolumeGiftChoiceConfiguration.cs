using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts;

internal sealed class CartVolumeGiftChoiceConfiguration : IEntityTypeConfiguration<CartVolumeGiftChoice>
{
    public void Configure(EntityTypeBuilder<CartVolumeGiftChoice> builder)
    {
        builder.ToTable("CartVolumeGiftChoices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PurchaseFingerprint).HasMaxLength(64).IsUnicode(false);
        builder.HasIndex(x => new { x.CartId, x.VendorBranchId, x.DiscountId }).IsUnique();
    }
}
