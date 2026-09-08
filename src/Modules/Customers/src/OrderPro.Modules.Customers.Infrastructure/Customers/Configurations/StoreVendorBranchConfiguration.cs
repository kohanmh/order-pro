using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Infrastructure.Customers.Configurations;

internal sealed class StoreVendorBranchConfiguration : IEntityTypeConfiguration<StoreVendorBranch>
{
    public void Configure(EntityTypeBuilder<StoreVendorBranch> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreId).IsRequired();
        builder.Property(x => x.VendorId).IsRequired();
        builder.Property(x => x.VendorBranchId).IsRequired();
    }
}