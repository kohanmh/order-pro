using OrderPro.Modules.Finance.Domain.FinanceMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Finance.Infrastructure.Finance.Configurations;

internal sealed class FinanceMutationReceiptConfiguration : IEntityTypeConfiguration<FinanceMutationReceipt>
{
    public void Configure(EntityTypeBuilder<FinanceMutationReceipt> builder)
    {
        builder.ToTable("FinanceMutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasMaxLength(64);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.Fingerprint).HasMaxLength(64);
    }
}
