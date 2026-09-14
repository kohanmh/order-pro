using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Returns;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ReturnRequestConfiguration : IEntityTypeConfiguration<ReturnRequest>
{
    public void Configure(EntityTypeBuilder<ReturnRequest> builder)
    {
        builder.ToTable("ReturnRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasMaxLength(32).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.ReturnRequest)
            .HasForeignKey(x => x.ReturnId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReturnLineConfiguration : IEntityTypeConfiguration<ReturnLine>
{
    public void Configure(EntityTypeBuilder<ReturnLine> builder)
    {
        builder.ToTable("ReturnLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProductNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ProductSkuSnapshot).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Resolution).HasMaxLength(32).IsRequired();
    }
}

internal sealed class ReturnItemConfiguration : IEntityTypeConfiguration<ReturnItem>
{
    public void Configure(EntityTypeBuilder<ReturnItem> builder)
    {
        builder.ToTable("ReturnItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Condition).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Resolution).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.LotNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.ReturnRequestId, x.OrderLineId }).IsUnique();
        builder.HasOne(x => x.ReturnRequest)
            .WithMany()
            .HasForeignKey(x => x.ReturnRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReturnReceiptConfiguration : IEntityTypeConfiguration<ReturnReceipt>
{
    public void Configure(EntityTypeBuilder<ReturnReceipt> builder)
    {
        builder.ToTable("ReturnReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReceiptNumber).HasMaxLength(60).IsRequired();
        builder.HasIndex(x => x.ReceiptNumber).IsUnique();
        builder.HasIndex(x => new { x.ReturnRequestId, x.ReceivedAtUtc });
        builder.HasOne(x => x.ReturnRequest)
            .WithMany()
            .HasForeignKey(x => x.ReturnRequestId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ReturnReceiptLineConfiguration : IEntityTypeConfiguration<ReturnReceiptLine>
{
    public void Configure(EntityTypeBuilder<ReturnReceiptLine> builder)
    {
        builder.ToTable("ReturnReceiptLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InspectedCondition).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.ReturnReceiptId, x.ReturnItemId }).IsUnique();
        builder.HasOne(x => x.ReturnReceipt)
            .WithMany()
            .HasForeignKey(x => x.ReturnReceiptId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ReturnItem)
            .WithMany()
            .HasForeignKey(x => x.ReturnItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class DriverLiabilityConfiguration : IEntityTypeConfiguration<DriverLiability>
{
    public void Configure(EntityTypeBuilder<DriverLiability> builder)
    {
        builder.ToTable("DriverLiabilities");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Reason).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Note).HasMaxLength(300).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.RouteId, x.OrderLineId, x.Reason }).IsUnique();
        builder.HasIndex(x => new { x.DriverId, x.Status, x.CreatedAtUtc });
    }
}
