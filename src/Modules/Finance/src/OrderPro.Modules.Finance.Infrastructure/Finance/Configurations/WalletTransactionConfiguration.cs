using OrderPro.Modules.Finance.Domain.WalletTransactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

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
    }
}
