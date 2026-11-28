using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Categories.CategoryMethodRestrictions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Catalog.Infrastructure.CatalogMutationReceipts.Configurations;

internal sealed class CategoryMethodRestrictionConfiguration : IEntityTypeConfiguration<CategoryMethodRestriction>
{
    public void Configure(EntityTypeBuilder<CategoryMethodRestriction> builder)
    {
        builder.ToTable("CategoryMethodRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(x => x.Category)
            .WithMany(x => x.MethodRestrictions)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
