using OrderPro.Modules.Pricing.Application.VendorPrices.Queries;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

internal sealed class GetAdminVendorPriceQueryHandler(
    IVendorPriceQueryRepository repository,
    ICustomerDirectoryApi customerApi,
    ICatalogProductDirectoryApi catalogApi)
    : IQueryHandler<GetAdminVendorPriceQuery, VendorPriceAdminDetailResponse>
{
    public async Task<Result<VendorPriceAdminDetailResponse>> Handle(
        GetAdminVendorPriceQuery request,
        CancellationToken cancellationToken)
    {
        VendorPriceDetailRow? row = await repository.GetAdminVendorPriceAsync(request.Id, cancellationToken);

        if (row is null)
        {
            return Result.Failure<VendorPriceAdminDetailResponse>(VendorPriceErrors.NotFound(request.Id));
        }

        Guid productId = row.ProductId;

        Task<IReadOnlyDictionary<Guid, string>> customersTask = customerApi.GetCustomerNamesAsync(
            row.CustomerId is Guid customerId && customerId != Guid.Empty ? [customerId] : [],
            cancellationToken);

        Task<IReadOnlyDictionary<Guid, string>> storesTask = customerApi.GetStoreNamesAsync(
            row.StoreId is Guid storeId && storeId != Guid.Empty ? [storeId] : [],
            cancellationToken);

        Task<IReadOnlyList<CatalogProductLookupItem>> productsTask = catalogApi.LookupProductsAsync(
            productId != Guid.Empty ? [productId] : [],
            cancellationToken);

        await Task.WhenAll(customersTask, storesTask, productsTask);

        string productName = (await productsTask).FirstOrDefault(item => item.Id == productId)?.Name ?? string.Empty;
        string customerName = NameOf(await customersTask, row.CustomerId);
        string storeName = NameOf(await storesTask, row.StoreId);

        return row.ToDetailResponse(productName, customerName, storeName);
    }

    private static string NameOf(IReadOnlyDictionary<Guid, string> names, Guid? id)
    {
        if (id is not Guid value || value == Guid.Empty)
        {
            return string.Empty;
        }

        return names.TryGetValue(value, out string? name) ? name : string.Empty;
    }
}

internal sealed class VendorPriceDetailRow
{
    public Guid Id { get; init; }
    public Guid VendorProductId { get; init; }
    public Guid? CustomerId { get; init; }
    public Guid? StoreId { get; init; }
    public int MinimumQuantity { get; init; }
    public decimal Price { get; init; }
    public decimal UnitCost { get; init; }
    public DateTime ValidFromUtc { get; init; }
    public DateTime? ValidUntilUtc { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public Guid ProductId { get; init; }
    public Guid? VendorBranchId { get; init; }
    public string? VendorBranchName { get; init; }
    public Guid? VendorId { get; init; }
    public string? VendorName { get; init; }
}
file static class VendorPriceDetailRowMapping
{
    public static VendorPriceAdminDetailResponse ToDetailResponse(
        this VendorPriceDetailRow row,
        string productName,
        string customerName,
        string storeName) =>
        new(
            row.Id,
            row.MinimumQuantity,
            row.Price,
            row.UnitCost,
            row.ValidFromUtc,
            row.ValidUntilUtc,
            row.ValidUntilUtc,
            row.IsActive,
            row.CreatedAtUtc,
            row.RowVersion is { Length: > 0 } ? Convert.ToBase64String(row.RowVersion) : string.Empty,
            ResolveScopeKind(row.CustomerId, row.StoreId),
            Named(row.CustomerId, customerName),
            Named(row.StoreId, storeName),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty ? new NamedRef(vendorId, row.VendorName ?? string.Empty) : null,
            row.VendorBranchId is Guid branchId && branchId != Guid.Empty ? new NamedRef(branchId, row.VendorBranchName ?? string.Empty) : null,
            new NamedRef(row.VendorProductId, productName));

    private static string ResolveScopeKind(Guid? customerId, Guid? storeId) => (storeId, customerId) switch
    {
        (not null, _) => "store",
        (_, not null) => "customer",
        _ => "global"
    };

    private static NamedRef? Named(Guid? id, string name)
    {
        if (id is not Guid value || value == Guid.Empty)
        {
            return null;
        }

        return new NamedRef(value, name);
    }
}
