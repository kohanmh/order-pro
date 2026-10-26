using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Products.Configurations;

internal sealed class ProductAudienceRestrictionConfiguration : IEntityTypeConfiguration<ProductAudienceRestriction>
{
    public void Configure(EntityTypeBuilder<ProductAudienceRestriction> builder)
    {
        builder.ToTable("ProductAudienceRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(30);
        builder.HasIndex(x => new { x.ProductId, x.Kind, x.AudienceId }).IsUnique();

        builder.HasOne(x => x.Product)
            .WithMany(x => x.AudienceRestrictions)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
