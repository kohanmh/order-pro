using OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class CustomerMutationReceiptConfiguration : IEntityTypeConfiguration<CustomerMutationReceipt>
{
    public void Configure(EntityTypeBuilder<CustomerMutationReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ResourceId).IsRequired();
    }
}