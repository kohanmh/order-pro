using OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class OrderableBranchesVendorMappingTests
{
    [Fact]
    public void Orderable_branches_response_carries_vendor_per_branch()
    {
        var branchId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        var response = new OrderableBranchesResponse(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [branchId],
            [new OrderableBranchItem(branchId, vendorId)]);

        Assert.Equal([branchId], response.VendorBranchIds);
        OrderableBranchItem item = Assert.Single(response.Branches!);
        Assert.Equal(branchId, item.VendorBranchId);
        Assert.Equal(vendorId, item.VendorId);
    }
}
