using OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Catalog.Infrastructure.CatalogMutationReceipts.Configurations;

internal sealed class CatalogMutationReceiptConfiguration : IEntityTypeConfiguration<CatalogMutationReceipt>
{
    public void Configure(EntityTypeBuilder<CatalogMutationReceipt> builder)
    {
        builder.ToTable("MutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ResourceId).IsRequired();
    }
}
