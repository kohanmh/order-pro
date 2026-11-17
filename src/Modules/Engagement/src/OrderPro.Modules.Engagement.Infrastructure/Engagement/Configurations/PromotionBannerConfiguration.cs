using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Banners;
using OrderPro.Modules.Engagement.Domain.Promotions;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("Promotions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(80).IsRequired();
        builder.Property(x => x.ValueKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        builder.Property(x => x.MinimumAmount).HasPrecision(18, 2);
        builder.Property(x => x.Budget).HasPrecision(18, 2);
        builder.Property(x => x.ReservedBudget).HasPrecision(18, 2);
        builder.Property(x => x.CommittedBudget).HasPrecision(18, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class PromotionReservationConfiguration : IEntityTypeConfiguration<PromotionReservation>
{
    public void Configure(EntityTypeBuilder<PromotionReservation> builder)
    {
        builder.ToTable("PromotionReservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(120).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.PromotionId, x.State });
        builder.HasOne(x => x.Promotion)
            .WithMany()
            .HasForeignKey(x => x.PromotionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BannerCustomerConfiguration : IEntityTypeConfiguration<BannerCustomer>
{
    public void Configure(EntityTypeBuilder<BannerCustomer> builder)
    {
        builder.ToTable("BannerCustomers");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.BannerId, x.CustomerId }).IsUnique();
    }
}

internal sealed class BannerCustomerCategoryConfiguration : IEntityTypeConfiguration<BannerCustomerCategory>
{
    public void Configure(EntityTypeBuilder<BannerCustomerCategory> builder)
    {
        builder.ToTable("BannerCustomerCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.BannerId, x.CustomerCategoryId }).IsUnique();
    }
}
