using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class SalesLineProductConfiguration : IEntityTypeConfiguration<SalesLineProduct>
{
    public void Configure(EntityTypeBuilder<SalesLineProduct> builder)
    {
        builder.ToTable("SalesLineProducts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SalesLineId, x.ProductId }).IsUnique();
    }
}
