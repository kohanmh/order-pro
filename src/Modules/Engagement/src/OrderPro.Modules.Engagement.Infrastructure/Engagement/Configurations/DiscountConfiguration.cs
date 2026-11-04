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

internal sealed class DiscountTierConfiguration : IEntityTypeConfiguration<DiscountTier>
{
    public void Configure(EntityTypeBuilder<DiscountTier> builder)
    {
        builder.ToTable("DiscountTiers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MinAmount).HasPrecision(18, 2);
        builder.Property(x => x.MaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.DiscountId, x.MinQuantity, x.MinAmount }).IsUnique();
    }
}

internal sealed class DiscountProductConfiguration : IEntityTypeConfiguration<DiscountProduct>
{
    public void Configure(EntityTypeBuilder<DiscountProduct> builder)
    {
        builder.ToTable("DiscountProducts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasDefaultValue(0);
        builder.HasIndex(x => new { x.DiscountId, x.ProductId }).IsUnique();
    }
}

internal sealed class DiscountCatalogCategoryConfiguration : IEntityTypeConfiguration<DiscountCatalogCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCatalogCategory> builder)
    {
        builder.ToTable("DiscountCatalogCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.CategoryId }).IsUnique();
    }
}

internal sealed class DiscountCustomerConfiguration : IEntityTypeConfiguration<DiscountCustomer>
{
    public void Configure(EntityTypeBuilder<DiscountCustomer> builder)
    {
        builder.ToTable("DiscountCustomers");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.CustomerId }).IsUnique();
    }
}

internal sealed class DiscountCustomerCategoryConfiguration : IEntityTypeConfiguration<DiscountCustomerCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCustomerCategory> builder)
    {
        builder.ToTable("DiscountCustomerCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.CustomerCategoryId }).IsUnique();
    }
}

internal sealed class DiscountStoreCategoryConfiguration : IEntityTypeConfiguration<DiscountStoreCategory>
{
    public void Configure(EntityTypeBuilder<DiscountStoreCategory> builder)
    {
        builder.ToTable("DiscountStoreCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.StoreCategoryId }).IsUnique();
    }
}

internal sealed class DiscountVendorConfiguration : IEntityTypeConfiguration<DiscountVendor>
{
    public void Configure(EntityTypeBuilder<DiscountVendor> builder)
    {
        builder.ToTable("DiscountVendors");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.VendorId }).IsUnique();
    }
}

internal sealed class DiscountReservationConfiguration : IEntityTypeConfiguration<DiscountReservation>
{
    public void Configure(EntityTypeBuilder<DiscountReservation> builder)
    {
        builder.ToTable("DiscountReservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.QuoteJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.TransitionIdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => x.OrderId).IsUnique();
        builder.HasIndex(x => new { x.State, x.ExpiresAtUtc });
        builder.Navigation(x => x.Entries).HasField("_entries");
        builder.HasMany(x => x.Entries)
            .WithOne(x => x.Reservation)
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DiscountReservationEntryConfiguration : IEntityTypeConfiguration<DiscountReservationEntry>
{
    public void Configure(EntityTypeBuilder<DiscountReservationEntry> builder)
    {
        builder.ToTable("DiscountReservationEntries");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ReservationId, x.DiscountId }).IsUnique();
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DiscountUsageConfiguration : IEntityTypeConfiguration<DiscountUsage>
{
    public void Configure(EntityTypeBuilder<DiscountUsage> builder)
    {
        builder.ToTable("DiscountUsages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.PromotionId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.DiscountId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.OrderId, x.PromotionId }).HasFilter("[PromotionId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderId, x.DiscountId }).IsUnique().HasFilter("[DiscountId] IS NOT NULL");
        builder.HasOne(x => x.Promotion)
            .WithMany()
            .HasForeignKey(x => x.PromotionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrderItemDiscountConfiguration : IEntityTypeConfiguration<OrderItemDiscount>
{
    public void Configure(EntityTypeBuilder<OrderItemDiscount> builder)
    {
        builder.ToTable("OrderItemDiscounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.OrderItemId, x.PromotionId }).IsUnique().HasFilter("[PromotionId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderItemId, x.DiscountId }).IsUnique().HasFilter("[DiscountId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderId, x.PromotionId });
        builder.HasIndex(x => new { x.OrderId, x.DiscountId });
        builder.HasOne(x => x.DiscountUsage)
            .WithMany()
            .HasForeignKey(x => x.DiscountUsageId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
