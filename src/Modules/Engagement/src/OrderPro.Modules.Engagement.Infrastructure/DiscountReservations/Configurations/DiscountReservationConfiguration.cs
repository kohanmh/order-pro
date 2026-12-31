using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Domain.DiscountReservations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountReservationConfiguration : IEntityTypeConfiguration<DiscountReservation>
{
    public void Configure(EntityTypeBuilder<DiscountReservation> builder)
    {
        builder.ToTable("DiscountReservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(IdempotencyFingerprintCapacity.MaxLength).IsRequired();
        builder.Property(x => x.QuoteJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(x => x.State).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.TransitionIdempotencyKey).HasMaxLength(IdempotencyKey.MaxLength);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.Entries).HasField("_entries");
        builder.HasMany(x => x.Entries)
            .WithOne(x => x.Reservation)
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
