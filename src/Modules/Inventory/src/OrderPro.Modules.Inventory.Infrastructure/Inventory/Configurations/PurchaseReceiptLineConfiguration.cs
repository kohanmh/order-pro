using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory.Configurations;

internal sealed class PurchaseReceiptLineConfiguration : IEntityTypeConfiguration<PurchaseReceiptLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReceiptLine> builder)
    {
        builder.ToTable("PurchaseReceiptLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LotNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.UnitCost).HasPrecision(15, 2);
    }
}
