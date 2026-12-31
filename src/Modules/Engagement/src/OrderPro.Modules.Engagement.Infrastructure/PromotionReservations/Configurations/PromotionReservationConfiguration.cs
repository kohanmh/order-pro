using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.PromotionReservations;
using OrderPro.Modules.Engagement.Domain.Promotions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Promotions.Configurations;

internal sealed class PromotionReservationConfiguration : IEntityTypeConfiguration<PromotionReservation>
{
    public void Configure(EntityTypeBuilder<PromotionReservation> builder)
    {
        builder.ToTable("PromotionReservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(PromotionReservation.MaxLedgerKeyLength).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength).IsRequired();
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
