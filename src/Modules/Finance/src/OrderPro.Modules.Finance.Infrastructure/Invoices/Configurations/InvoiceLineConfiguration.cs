using OrderPro.Modules.Finance.Domain.Invoices.InvoiceLines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Invoices.Configurations;

internal sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.TotalMinorUnits);
        builder.Ignore(x => x.NetMinorUnits);
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
        builder.Property(x => x.PricingSource).HasMaxLength(50);
        builder.Property(x => x.PricingReference).HasMaxLength(160);
        builder.Property(x => x.ProductNameSnapshot).HasMaxLength(300);
        builder.Property(x => x.ProductSkuSnapshot).HasMaxLength(100);
        builder.Property(x => x.UnitSnapshot).HasMaxLength(50);
        builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300);
    }
}
