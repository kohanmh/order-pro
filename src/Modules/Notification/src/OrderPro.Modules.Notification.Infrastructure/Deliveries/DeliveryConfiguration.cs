using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Deliveries;

internal sealed class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("Deliveries");
        builder.HasKey(delivery => delivery.Id);
        builder.Property(delivery => delivery.Channel).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(delivery => delivery.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(delivery => delivery.Destination).HasMaxLength(500).IsRequired();
        builder.Property(delivery => delivery.PayloadJson).HasMaxLength(8000).IsRequired();
        builder.Property(delivery => delivery.CorrelationId).HasMaxLength(160);
        builder.Property(delivery => delivery.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(delivery => delivery.LastError).HasMaxLength(200);
        builder.HasIndex(delivery => delivery.IdempotencyKey)
            .IsUnique()
            .HasDatabaseName("IX_Deliveries_Idempotency");
        builder.HasIndex(delivery => new { delivery.Status, delivery.NextAttemptAtUtc })
            .HasDatabaseName("IX_Deliveries_Due");
    }
}
