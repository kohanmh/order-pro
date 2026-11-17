using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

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
