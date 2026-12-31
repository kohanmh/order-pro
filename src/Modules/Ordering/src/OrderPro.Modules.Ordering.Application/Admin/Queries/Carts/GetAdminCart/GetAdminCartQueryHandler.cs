using OrderPro.Modules.Ordering.Domain.Carts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCart;

internal sealed class GetAdminCartQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityUserDirectoryApi identity,
    ICustomerDirectoryApi customers,
    IPricingQueryApi pricing,
    ICatalogQueryApi catalog)
    : IQueryHandler<GetAdminCartQuery, AdminCartDetailResponse>
{
    public async Task<Result<AdminCartDetailResponse>> Handle(
        GetAdminCartQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.Id,
                c.UserId,
                c.CustomerId,
                c.StoreId,
                c.CouponCodes,
                c.CreatedAtUtc,
                c.UpdatedAtUtc,
                c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @Id;

            SELECT
                i.Id,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.PriceId,
                i.Quantity,
                i.ProductMinimumQuantity,
                i.ProductMaximumQuantity,
                i.PackSize,
                i.OfferMinimumQuantity,
                i.UnitPriceMinorUnits,
                i.Currency,
                i.PricedAtUtc,
                i.PriceValidFromUtc,
                i.PriceValidUntilUtc,
                i.RowVersion
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @Id
            ORDER BY i.VendorId, i.Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        CartRow? cart = await grid.ReadSingleOrDefaultAsync<CartRow>();
        List<ItemRow> itemRows = (await grid.ReadAsync<ItemRow>()).AsList();
        if (cart is null)
        {
            return Result.Failure<AdminCartDetailResponse>(CartErrors.NotFound(request.Id));
        }

        Guid[] userIds = cart.UserId == Guid.Empty ? [] : [cart.UserId];
        Guid[] customerIds = cart.CustomerId == Guid.Empty ? [] : [cart.CustomerId];
        Guid[] storeIds = cart.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [];
        Guid[] branchIds =
        [
            .. itemRows
                .Where(item => item.VendorBranchId is Guid branchId && branchId != Guid.Empty)
                .Select(item => item.VendorBranchId!.Value)
                .Distinct()
        ];
        Guid[] productIds =
        [
            .. itemRows
                .Select(item => item.ProductId)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        IReadOnlyDictionary<Guid, IdentityUserLookup> userMap = userIds.Length == 0
            ? new Dictionary<Guid, IdentityUserLookup>()
            : await identity.GetUsersByIdsAsync(userIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> customerMap = customerIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeMap = storeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await customers.GetStoreNamesAsync(storeIds, cancellationToken);
        (IReadOnlyDictionary<Guid, CatalogProductLookupItem> productMap,
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branchMap) =
            await CartLookups.LoadAsync(catalog, pricing, productIds, branchIds, cancellationToken);

        userMap.TryGetValue(cart.UserId, out IdentityUserLookup? user);
        string userName = user is null ? string.Empty : $"{user.FirstName} {user.LastName}".Trim();
        customerMap.TryGetValue(cart.CustomerId, out string? customerName);

        AdminCartNamedRef? store = null;
        if (cart.StoreId is Guid cartStoreId && cartStoreId != Guid.Empty)
        {
            storeMap.TryGetValue(cartStoreId, out string? storeName);
            store = new AdminCartNamedRef(cartStoreId, storeName ?? string.Empty);
        }

        Dictionary<Guid, string> vendorNames = [];
        foreach (VendorBranchLookupItem branch in branchMap.Values)
        {
            if (branch.VendorId != Guid.Empty && !vendorNames.ContainsKey(branch.VendorId))
            {
                vendorNames[branch.VendorId] = branch.VendorName;
            }
        }

        List<AdminCartVendorGroupResponse> items = [.. itemRows
            .GroupBy(row => row.VendorId)
            .Select(group => new AdminCartVendorGroupResponse(
                new AdminCartNamedRef(
                    group.Key,
                    vendorNames.GetValueOrDefault(group.Key) ?? string.Empty),
                [.. group.Select(row => MapItem(row, branchMap, productMap))]))];

        string[] coupons = string.IsNullOrWhiteSpace(cart.CouponCodes)
            ? []
            : cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return new AdminCartDetailResponse(
            cart.Id,
            new AdminCartNamedRef(cart.UserId, userName),
            new AdminCartNamedRef(cart.CustomerId, customerName ?? string.Empty),
            store,
            coupons,
            cart.CreatedAtUtc,
            cart.UpdatedAtUtc,
            RowVersionParser.ToBase64(cart.RowVersion),
            items);
    }

    private static AdminCartDetailItemResponse MapItem(
        ItemRow row,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches,
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> catalogProducts)
    {
        AdminCartNamedRef? vendorBranch = null;
        if (row.VendorBranchId is Guid branchId
            && branchId != Guid.Empty)
        {
            string name = branches.TryGetValue(branchId, out VendorBranchLookupItem? branch)
                ? branch.Name
                : string.Empty;
            vendorBranch = new AdminCartNamedRef(branchId, name);
        }

        string productName = catalogProducts.TryGetValue(row.ProductId, out CatalogProductLookupItem? product)
            ? product.Name
            : string.Empty;

        return new AdminCartDetailItemResponse(
            row.Id,
            row.ProductId,
            new AdminCartNamedRef(row.ProductId, productName),
            row.VendorProductId,
            row.PriceId,
            vendorBranch,
            row.Quantity,
            row.ProductMinimumQuantity,
            row.ProductMaximumQuantity,
            row.PackSize,
            row.OfferMinimumQuantity,
            row.UnitPriceMinorUnits,
            checked(row.UnitPriceMinorUnits * row.Quantity),
            row.Currency,
            row.PricedAtUtc,
            row.PriceValidFromUtc,
            row.PriceValidUntilUtc,
            RowVersionParser.ToBase64(row.RowVersion));
    }

    private sealed record CartRow(
        Guid Id,
        Guid UserId,
        Guid CustomerId,
        Guid? StoreId,
        string CouponCodes,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc,
        byte[] RowVersion);

    private sealed record ItemRow(
        Guid Id,
        Guid ProductId,
        Guid VendorProductId,
        Guid VendorId,
        Guid? VendorBranchId,
        Guid PriceId,
        int Quantity,
        int ProductMinimumQuantity,
        int ProductMaximumQuantity,
        int PackSize,
        int OfferMinimumQuantity,
        long UnitPriceMinorUnits,
        string Currency,
        DateTime PricedAtUtc,
        DateTime PriceValidFromUtc,
        DateTime? PriceValidUntilUtc,
        byte[] RowVersion);
}
