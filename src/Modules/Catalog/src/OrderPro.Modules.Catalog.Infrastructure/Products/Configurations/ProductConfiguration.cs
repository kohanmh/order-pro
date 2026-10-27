using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Products.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.FirstValidOrderQuantity);
        builder.Ignore(x => x.PackPrice);
        builder.Property(x => x.Name).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(350).IsRequired();
        builder.Property(x => x.Sku).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Barcode).HasMaxLength(100);
        builder.Property(x => x.SearchName).HasMaxLength(300).IsRequired();
        builder.Property(x => x.OutsourceId).HasMaxLength(500);
        builder.Property(x => x.Description).HasColumnType("nvarchar(max)").IsRequired(false);
        builder.Property(x => x.Unit).HasConversion(unit => unit.ToString(),value => ProductUnitStorage.Parse(value)).HasMaxLength(20);
        builder.Property(x => x.BasePrice).HasPrecision(15, 2);
        builder.Property(x => x.ConsumerPrice).HasPrecision(15, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.Sku).IsUnique();
        builder.HasIndex(x => x.Barcode);
        builder.HasIndex(x => x.SearchName);
        builder.HasIndex(x => new { x.IsActive, x.IsFeatured, x.SortOrder });

        builder.Navigation(x => x.CategoryMemberships).HasField("_categoryMemberships");
        builder.Navigation(x => x.AudienceRestrictions).HasField("_audienceRestrictions");
        builder.Navigation(x => x.Images).HasField("_images");
        builder.Navigation(x => x.WishlistItems).HasField("_wishlistItems");
        builder.Navigation(x => x.HomepageSectionProducts).HasField("_homepageSectionProducts");

        builder.HasOne(x => x.Brand)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.BrandId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.TaxRate)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.TaxRateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.CategoryMemberships)
            .WithOne(x => x.Product)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.ClientCascade);

        builder.HasMany(x => x.AudienceRestrictions)
            .WithOne(x => x.Product)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.ClientCascade);

        builder.HasMany(x => x.Images)
            .WithOne(x => x.Product)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.WishlistItems)
            .WithOne(x => x.Product)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.HomepageSectionProducts)
            .WithOne(x => x.Product)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
