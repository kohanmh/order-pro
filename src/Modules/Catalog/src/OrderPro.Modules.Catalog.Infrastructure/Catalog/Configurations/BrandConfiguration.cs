using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Brands;

namespace OrderPro.Modules.Catalog.Infrastructure.Catalog.Configurations;

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("Brands");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(300).IsRequired();
        builder.Property(x => x.SearchName).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(350).IsRequired();
        builder.Property(x => x.LatinName).HasMaxLength(300);
        builder.Property(x => x.ImagePath).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Property(x=>x.OutSourceID).HasMaxLength(50).IsRequired(false);

        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.SearchName);
        builder.HasIndex(x => new { x.IsActive, x.Priority });

        builder.Navigation(x => x.Products).HasField("_products");

        builder.HasMany(x => x.Products)
            .WithOne(x => x.Brand)
            .HasForeignKey(x => x.BrandId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
