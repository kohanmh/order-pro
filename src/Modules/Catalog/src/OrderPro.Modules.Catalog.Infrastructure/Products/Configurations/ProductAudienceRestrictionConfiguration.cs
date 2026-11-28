using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductAudienceRestrictions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Catalog.Infrastructure.Products.Configurations;

internal sealed class ProductAudienceRestrictionConfiguration : IEntityTypeConfiguration<ProductAudienceRestriction>
{
    public void Configure(EntityTypeBuilder<ProductAudienceRestriction> builder)
    {
        builder.ToTable("ProductAudienceRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.AudienceRestrictions)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
