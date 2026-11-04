using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesLines;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class SalesLineConfiguration : IEntityTypeConfiguration<SalesLine>
{
    public void Configure(EntityTypeBuilder<SalesLine> builder)
    {
        builder.ToTable("SalesLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.OutSourceId).HasPrecision(18, 3);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Navigation(x => x.Products).HasField("_products");
        builder.HasMany(x => x.Products)
            .WithOne(x => x.SalesLine)
            .HasForeignKey(x => x.SalesLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
