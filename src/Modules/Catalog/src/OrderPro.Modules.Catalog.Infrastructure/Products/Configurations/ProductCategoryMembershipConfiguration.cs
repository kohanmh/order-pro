using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Products.Configurations;

internal sealed class ProductCategoryMembershipConfiguration : IEntityTypeConfiguration<ProductCategoryMembership>
{
    public void Configure(EntityTypeBuilder<ProductCategoryMembership> builder)
    {
        builder.ToTable("ProductCategories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProductId).IsRequired();
        builder.Property(x => x.CategoryId).IsRequired();
        builder.HasIndex(x => new { x.ProductId, x.CategoryId }).IsUnique();

        builder.HasOne(x => x.Product)
            .WithMany(x => x.CategoryMemberships)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.ClientCascade);

        builder.HasOne(x => x.Category)
            .WithMany(x => x.ProductMemberships)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
