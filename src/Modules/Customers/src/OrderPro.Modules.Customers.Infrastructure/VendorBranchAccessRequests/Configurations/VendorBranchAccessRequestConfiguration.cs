using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Customers.Domain.VendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Infrastructure.VendorBranchAccessRequests.Configurations;

internal sealed class VendorBranchAccessRequestConfiguration : IEntityTypeConfiguration<VendorBranchAccessRequest>
{
    public void Configure(EntityTypeBuilder<VendorBranchAccessRequest> builder)
    {
        throw new NotImplementedException();
    }
}