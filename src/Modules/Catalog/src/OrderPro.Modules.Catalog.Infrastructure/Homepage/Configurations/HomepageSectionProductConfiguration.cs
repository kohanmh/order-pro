using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageSectionProducts;
using OrderPro.Modules.Catalog.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Catalog.Infrastructure.Homepage.Configurations;

internal sealed class HomepageSectionProductConfiguration : IEntityTypeConfiguration<HomepageSectionProduct>
{
    public void Configure(EntityTypeBuilder<HomepageSectionProduct> builder)
    {
        builder.ToTable("HomepageSectionProducts");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Section)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.SectionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Product)
            .WithMany(x => x.HomepageSectionProducts)
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
