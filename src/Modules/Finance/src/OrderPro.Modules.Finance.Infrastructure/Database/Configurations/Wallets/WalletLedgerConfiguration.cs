using OrderPro.Modules.Finance.Domain.WalletLedgers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class WalletLedgerConfiguration : IEntityTypeConfiguration<WalletLedger>
{
    public void Configure(EntityTypeBuilder<WalletLedger> builder)
    {
        builder.ToTable("WalletLedger");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(OrderPro.BuildingBlocks.Domain.IdempotencyKey.MaxLength).IsRequired();
    }
}
