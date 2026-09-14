using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.TaxRates;

namespace OrderPro.Modules.Catalog.Infrastructure.Catalog.Configurations;

internal sealed class TaxRateConfiguration : IEntityTypeConfiguration<TaxRate>
{
    public void Configure(EntityTypeBuilder<TaxRate> builder)
    {
        builder.ToTable("TaxRates");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Percent).HasPrecision(5, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => x.IsDefault)
            .IsUnique()
            .HasFilter("[IsActive] = 1 AND [IsDefault] = 1");

        builder.Navigation(x => x.Categories).HasField("_categories");
        builder.Navigation(x => x.Products).HasField("_products");

        builder.HasMany(x => x.Categories)
            .WithOne(x => x.TaxRate)
            .HasForeignKey(x => x.TaxRateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Products)
            .WithOne(x => x.TaxRate)
            .HasForeignKey(x => x.TaxRateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
