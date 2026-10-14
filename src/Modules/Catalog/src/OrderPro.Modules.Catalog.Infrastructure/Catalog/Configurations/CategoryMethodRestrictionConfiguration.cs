using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.Categories;

namespace OrderPro.Modules.Catalog.Infrastructure.Catalog.Configurations;

internal sealed class CategoryMethodRestrictionConfiguration : IEntityTypeConfiguration<CategoryMethodRestriction>
{
    public void Configure(EntityTypeBuilder<CategoryMethodRestriction> builder)
    {
        builder.ToTable("CategoryMethodRestrictions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.CategoryId, x.Kind, x.MethodId }).IsUnique();

        builder.HasOne(x => x.Category)
            .WithMany(x => x.MethodRestrictions)
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.ClientCascade);
    }
}
