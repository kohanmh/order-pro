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

internal sealed class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.ToTable("Banners");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.MediaObjectKey).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.TargetPath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.AudienceJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.IsActive, x.SortOrder });
    }
}
