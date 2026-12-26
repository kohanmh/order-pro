using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;

internal sealed class GetAdminVendorPriceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customerApi,
    ICatalogApi catalogApi)
    : IQueryHandler<GetAdminVendorPriceQuery, VendorPriceAdminDetailResponse>
{
    public async Task<Result<VendorPriceAdminDetailResponse>> Handle(
        GetAdminVendorPriceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                p.[Id] AS {nameof(VendorPriceDetailRow.Id)},
                p.[VendorProductId] AS {nameof(VendorPriceDetailRow.VendorProductId)},
                p.[CustomerId] AS {nameof(VendorPriceDetailRow.CustomerId)},
                p.[StoreId] AS {nameof(VendorPriceDetailRow.StoreId)},
                p.[MinimumQuantity] AS {nameof(VendorPriceDetailRow.MinimumQuantity)},
                p.[Price] AS {nameof(VendorPriceDetailRow.Price)},
                p.[UnitCost] AS {nameof(VendorPriceDetailRow.UnitCost)},
                p.[ValidFromUtc] AS {nameof(VendorPriceDetailRow.ValidFromUtc)},
                p.[ValidUntilUtc] AS {nameof(VendorPriceDetailRow.ValidUntilUtc)}, 
                p.[IsActive] AS {nameof(VendorPriceDetailRow.IsActive)},
                p.[CreatedAtUtc] AS {nameof(VendorPriceDetailRow.CreatedAtUtc)},
                p.[RowVersion] AS {nameof(VendorPriceDetailRow.RowVersion)},
                vp.[ProductId] AS {nameof(ProductJoin.ProductId)},
                b.[Id] AS {nameof(BranchJoin.VendorBranchId)},
                b.[Name] AS {nameof(BranchJoin.VendorBranchName)},
                v.[Id] AS {nameof(VendorJoin.VendorId)},
                v.[Name] AS {nameof(VendorJoin.VendorName)}
            FROM [pricing].VendorPrices AS p
            INNER JOIN [pricing].VendorProducts AS vp ON vp.Id = p.VendorProductId
            LEFT JOIN [pricing].VendorBranches AS b ON b.Id = vp.VendorBranchId
            LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
            WHERE p.Id = @Id;
            """;

        VendorPriceDetailRow? row = (await connection.QueryAsync<
            VendorPriceDetailRow,
            ProductJoin,
            BranchJoin,
            VendorJoin,
            VendorPriceDetailRow>(
            sql,
            (price, product, branch, vendor) =>
            {
                price.Product = product;
                price.Branch = branch;
                price.Vendor = vendor;
                return price;
            },
            new { request.Id },
            splitOn: $"{nameof(ProductJoin.ProductId)},{nameof(BranchJoin.VendorBranchId)},{nameof(VendorJoin.VendorId)}"))
            .FirstOrDefault();

        if (row is null)
        {
            return Result.Failure<VendorPriceAdminDetailResponse>(VendorPriceErrors.NotFound(request.Id));
        }

        Guid productId = row.Product?.ProductId ?? Guid.Empty;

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
    public ProductJoin? Product { get; set; }
    public BranchJoin? Branch { get; set; }
    public VendorJoin? Vendor { get; set; }
}

internal sealed class ProductJoin
{
    public Guid ProductId { get; init; }
}

internal sealed class BranchJoin
{
    public Guid VendorBranchId { get; init; }
    public string? VendorBranchName { get; init; }
}

internal sealed class VendorJoin
{
    public Guid VendorId { get; init; }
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
            row.Vendor is { VendorId: var vendorId } && vendorId != Guid.Empty ? new NamedRef(vendorId, row.Vendor.VendorName ?? string.Empty) : null,
            row.Branch is { VendorBranchId: var branchId } && branchId != Guid.Empty ? new NamedRef(branchId, row.Branch.VendorBranchName ?? string.Empty) : null,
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
