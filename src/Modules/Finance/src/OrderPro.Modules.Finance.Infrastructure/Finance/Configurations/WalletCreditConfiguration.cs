using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Finance.Domain.Credits;
using OrderPro.Modules.Finance.Domain.Wallets;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class CreditAccountConfiguration : IEntityTypeConfiguration<CreditAccount>
{
    public void Configure(EntityTypeBuilder<CreditAccount> builder)
    {
        builder.ToTable("CreditAccounts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.AvailableMinorUnits);
        builder.HasIndex(x => x.CustomerId).IsUnique();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class CreditReservationConfiguration : IEntityTypeConfiguration<CreditReservation>
{
    public void Configure(EntityTypeBuilder<CreditReservation> builder)
    {
        builder.ToTable("CreditReservations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(x => x.OrderId).IsUnique();
        builder.HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CreditLedgerConfiguration : IEntityTypeConfiguration<CreditLedger>
{
    public void Configure(EntityTypeBuilder<CreditLedger> builder)
    {
        builder.ToTable("CreditLedger");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.CustomerId, x.OccurredAtUtc });
    }
}

internal sealed class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("Wallets");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.CustomerId).IsUnique();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class WalletLedgerConfiguration : IEntityTypeConfiguration<WalletLedger>
{
    public void Configure(EntityTypeBuilder<WalletLedger> builder)
    {
        builder.ToTable("WalletLedger");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => new { x.CustomerId, x.OccurredAtUtc });
    }
}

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
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsFixedLength();
        builder.Property(x => x.ReviewIdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.ReviewFingerprint).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => x.ReviewIdempotencyKey).IsUnique().HasFilter("[ReviewIdempotencyKey] <> ''");
        builder.HasIndex(x => new { x.WalletId, x.Status, x.CreatedAtUtc });
        builder.HasOne(x => x.Wallet)
            .WithMany()
            .HasForeignKey(x => x.WalletId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("WalletTransactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TransactionType).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Ignore(x => x.IsCredit);
        builder.Ignore(x => x.SignedAmount);
        builder.HasIndex(x => new { x.WalletId, x.CreatedAtUtc });
        builder.HasIndex(x => x.TopUpRequestId).IsUnique().HasFilter("[TopUpRequestId] IS NOT NULL");
    }
}
