using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class CheckoutVendorBranchActiveTests
{
    [Fact]
    public async Task Inactive_vendor_branch_is_rejected()
    {
        var branchId = Guid.NewGuid();
        CartItem item = Item(branchId);
        var lookup = new FakeVendorBranchLookup(new VendorBranchLookupItem(
            branchId,
            "شعبه",
            Guid.NewGuid(),
            "فروشنده",
            false));

        Result result = await CheckoutWorkflow.EnsureVendorBranchesActiveAsync(
            [item],
            lookup,
            "token",
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.VendorBranchInactive, result.Error);
    }

    [Fact]
    public async Task Active_vendor_branch_is_accepted()
    {
        var branchId = Guid.NewGuid();
        CartItem item = Item(branchId);
        var lookup = new FakeVendorBranchLookup(new VendorBranchLookupItem(
            branchId,
            "شعبه",
            Guid.NewGuid(),
            "فروشنده",
            true));

        Result result = await CheckoutWorkflow.EnsureVendorBranchesActiveAsync(
            [item],
            lookup,
            "token",
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private static CartItem Item(Guid vendorBranchId)
    {
        DateTime at = new(2026, 10, 31, 12, 0, 0, DateTimeKind.Utc);
        return OrderingFactory.Value(CartItem.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            vendorBranchId,
            Guid.NewGuid(),
            1,
            100,
            "IRR",
            at,
            at.AddMinutes(-1),
            at.AddMinutes(1)));
    }

    private sealed class FakeVendorBranchLookup(VendorBranchLookupItem item) : IVendorBranchLookupClient
    {
        public Task<IReadOnlyDictionary<Guid, VendorBranchLookupItem>> GetByIdsAsync(
            IReadOnlyList<Guid> vendorBranchIds,
            string accessToken,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, VendorBranchLookupItem>>(
                new Dictionary<Guid, VendorBranchLookupItem> { [item.Id] = item });
    }
}
