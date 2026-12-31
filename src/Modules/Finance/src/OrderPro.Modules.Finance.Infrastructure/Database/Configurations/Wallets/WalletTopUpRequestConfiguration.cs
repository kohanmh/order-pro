using OrderPro.Modules.Finance.Domain.Wallets;
using OrderPro.Modules.Finance.Domain.WalletTopUpRequests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class WalletTopUpRequestConfiguration : IEntityTypeConfiguration<WalletTopUpRequest>
{
    public void Configure(EntityTypeBuilder<WalletTopUpRequest> builder)
    {
        builder.ToTable("WalletTopUpRequests");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReferenceNumber).HasMaxLength(100);
        builder.Property(x => x.ReceiptObjectKey).HasMaxLength(500);
        builder.Property(x => x.Note).HasMaxLength(2000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ReviewNote).HasMaxLength(2000);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(OrderPro.BuildingBlocks.Domain.IdempotencyKey.MaxLength);
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsFixedLength();
        builder.Property(x => x.ReviewIdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.ReviewFingerprint).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.Wallet)
            .WithMany()
            .HasForeignKey(x => x.WalletId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
