using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Homepage;

namespace OrderPro.Modules.Catalog.Infrastructure.Catalog.Configurations;

internal sealed class HomepageSectionProductConfiguration : IEntityTypeConfiguration<HomepageSectionProduct>
{
    public void Configure(EntityTypeBuilder<HomepageSectionProduct> builder)
    {
        builder.ToTable("HomepageSectionProducts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.SectionId, x.ProductId }).IsUnique();
        builder.HasIndex(x => new { x.SectionId, x.SortOrder });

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
