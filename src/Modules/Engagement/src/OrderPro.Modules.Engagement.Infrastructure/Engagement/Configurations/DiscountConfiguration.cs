using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountConfiguration : IEntityTypeConfiguration<Discount>
{
    public void Configure(EntityTypeBuilder<Discount> builder)
    {
        builder.ToTable("Discounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ValueKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.QuantityUnit)
            .HasConversion(unit => unit.ToString(), value => DiscountQuantityUnits.Parse(value))
            .HasMaxLength(10);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        builder.Property(x => x.MinimumCartAmount).HasPrecision(18, 2);
        builder.Property(x => x.MaximumDiscountAmount).HasPrecision(18, 2);
        builder.Property(x => x.OutsourceId).HasPrecision(18, 3);
        builder.Property(x => x.OutsourceProductDiscountGroupId).HasPrecision(18, 3);
        builder.Property(x => x.OutsourceProductId).HasPrecision(18, 3);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.IsActive, x.StartsAtUtc, x.EndsAtUtc, x.Priority });
        builder.Navigation(x => x.Tiers).HasField("_tiers");
        builder.HasMany(x => x.Tiers)
            .WithOne(x => x.Discount)
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Cascade);
        MapTargets(builder, x => x.Products, "_products");
        MapTargets(builder, x => x.CatalogCategories, "_catalogCategories");
        MapTargets(builder, x => x.Customers, "_customers");
        MapTargets(builder, x => x.CustomerCategories, "_customerCategories");
        MapTargets(builder, x => x.StoreCategories, "_storeCategories");
        MapTargets(builder, x => x.Vendors, "_vendors");
    }

    private static void MapTargets<TTarget>(
        EntityTypeBuilder<Discount> builder,
        System.Linq.Expressions.Expression<Func<Discount, IEnumerable<TTarget>?>> navigation,
        string fieldName)
        where TTarget : class
    {
        builder.Navigation(navigation).HasField(fieldName);
        builder.HasMany(navigation)
            .WithOne(nameof(DiscountTier.Discount))
            .HasForeignKey(nameof(DiscountTier.DiscountId))
            .OnDelete(DeleteBehavior.Cascade);
    }
}
