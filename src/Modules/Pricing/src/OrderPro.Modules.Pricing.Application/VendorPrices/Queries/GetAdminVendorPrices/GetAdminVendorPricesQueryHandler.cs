using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;
using OrderPro.Modules.Pricing.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed class GetAdminVendorPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerLookupClient customerLookup,
    IStoreLookupClient storeLookup,
    ICatalogClient catalog)
    : IQueryHandler<GetAdminVendorPricesQuery, PaginatedResult<VendorPriceAdminResponse>>
{
    public async Task<Result<PaginatedResult<VendorPriceAdminResponse>>> Handle(
        GetAdminVendorPricesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        Guid? vendorId = EmptyToNull(request.VendorId);
        Guid? branchId = EmptyToNull(request.BranchId);
        Guid? vendorProductId = EmptyToNull(request.VendorProductId);
        Guid? customerId = EmptyToNull(request.CustomerId);
        Guid? storeId = EmptyToNull(request.StoreId);

        Guid[]? catalogProductIds = null;
        if (!string.IsNullOrWhiteSpace(term))
        {
            IReadOnlyList<ProductLookupDto> matched = await catalog.SearchProductsAsync(term, cancellationToken);
            catalogProductIds = [.. matched.Select(x => x.Id).Where(x => x != Guid.Empty).Distinct()];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();

        var parameters = new
        {
            Search = term,
            VendorId = vendorId,
            BranchId = branchId,
            VendorProductId = vendorProductId,
            CustomerId = customerId,
            StoreId = storeId,
            request.IsActive,
            request.ValidFromUtc,
            request.ValidToUtc,
            HasCatalogMatches = catalogProductIds is { Length: > 0 } ? 1 : 0,
            CatalogProductIds = catalogProductIds is { Length: > 0 } ? catalogProductIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {VendorPriceAdminSql.FromAndWhere};",
            parameters);

        string dataSql =
            $"""
            {VendorPriceAdminSql.Select}
            {VendorPriceAdminSql.FromAndWhere}
            ORDER BY p.ValidFromUtc DESC, p.MinimumQuantity DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<VendorPriceRow> rows = (await connection.QueryAsync<VendorPriceRow>(
            dataSql,
            new
            {
                parameters.Search,
                parameters.VendorId,
                parameters.BranchId,
                parameters.VendorProductId,
                parameters.CustomerId,
                parameters.StoreId,
                parameters.IsActive,
                parameters.ValidFromUtc,
                parameters.ValidToUtc,
                parameters.HasCatalogMatches,
                parameters.CatalogProductIds,
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        IReadOnlyList<VendorPriceAdminResponse> items = await VendorPriceAdminMapping.ToResponses(
            rows,
            customerLookup,
            storeLookup,
            catalog,
            cancellationToken);

        return new PaginatedResult<VendorPriceAdminResponse>([.. items], page, pageSize, totalCount);
    }

    private static Guid? EmptyToNull(Guid? value) =>
        value is Guid id && id != Guid.Empty ? id : null;
}

internal static class VendorPriceAdminSql
{
    public const string Select =
        """
        SELECT
            p.Id,
            p.VendorProductId,
            p.CustomerId,
            p.StoreId,
            p.MinimumQuantity,
            p.Price,
            p.UnitCost,
            p.ValidFromUtc,
            p.ValidUntilUtc,
            p.IsActive,
            p.CreatedByUserId,
            p.CreatedAtUtc,
            p.RowVersion,
            vp.ProductId,
            vp.VendorSku,
            v.Id AS VendorId,
            v.Name AS VendorName
        """;

    public const string FromAndWhere =
        """
        FROM [pricing].VendorPrices AS p
        INNER JOIN [pricing].VendorProducts AS vp ON vp.Id = p.VendorProductId
        LEFT JOIN [pricing].VendorBranches AS b ON b.Id = vp.VendorBranchId
        LEFT JOIN [pricing].Vendors AS v ON v.Id = b.VendorId
        WHERE
            (@VendorId IS NULL OR v.Id = @VendorId)
            AND (@BranchId IS NULL OR vp.VendorBranchId = @BranchId)
            AND (@VendorProductId IS NULL OR p.VendorProductId = @VendorProductId)
            AND (@CustomerId IS NULL OR p.CustomerId = @CustomerId)
            AND (@StoreId IS NULL OR p.StoreId = @StoreId)
            AND (@IsActive IS NULL OR p.IsActive = @IsActive)
            AND (@ValidFromUtc IS NULL OR p.ValidFromUtc >= @ValidFromUtc)
            AND (@ValidToUtc IS NULL OR p.ValidFromUtc <= @ValidToUtc OR (p.ValidUntilUtc IS NOT NULL AND p.ValidUntilUtc <= @ValidToUtc))
            AND (
                @Search IS NULL
                OR @Search = ''
                OR CONVERT(nvarchar(50), p.Price) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.VendorProductId) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), vp.ProductId) LIKE '%' + @Search + '%'
                OR LOWER(v.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(vp.VendorSku, '')) LIKE '%' + LOWER(@Search) + '%'
                OR (
                    @HasCatalogMatches = 1
                    AND vp.ProductId IN @CatalogProductIds
                )
            )
        """;
}

internal sealed record VendorPriceRow(
    Guid Id,
    Guid VendorProductId,
    Guid? CustomerId,
    Guid? StoreId,
    int MinimumQuantity,
    decimal Price,
    decimal UnitCost,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    bool IsActive,
    Guid? CreatedByUserId,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    Guid ProductId,
    string? VendorSku,
    Guid? VendorId,
    string? VendorName);

internal static class VendorPriceAdminMapping
{
    public static async Task<IReadOnlyList<VendorPriceAdminResponse>> ToResponses(
        IReadOnlyList<VendorPriceRow> rows,
        ICustomerLookupClient customerLookup,
        IStoreLookupClient storeLookup,
        ICatalogClient catalog,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        return await MapRows(rows, customerLookup, storeLookup, catalog, cancellationToken);
    }

    public static async Task<VendorPriceAdminResponse> ToResponse(
        VendorPriceRow row,
        ICustomerLookupClient customerLookup,
        IStoreLookupClient storeLookup,
        ICatalogClient catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<VendorPriceAdminResponse> items = await MapRows(
            [row],
            customerLookup,
            storeLookup,
            catalog,
            cancellationToken);
        return items[0];
    }

    private static async Task<IReadOnlyList<VendorPriceAdminResponse>> MapRows(
        IReadOnlyList<VendorPriceRow> rows,
        ICustomerLookupClient customerLookup,
        IStoreLookupClient storeLookup,
        ICatalogClient catalog,
        CancellationToken cancellationToken)
    {
        Guid[] customerIds = [.. rows
            .Select(r => r.CustomerId)
            .Where(id => id is Guid value && value != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct()];
        Guid[] storeIds = [.. rows
            .Select(r => r.StoreId)
            .Where(id => id is Guid value && value != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct()];
        Guid[] productIds = [.. rows
            .Select(r => r.ProductId)
            .Where(id => id != Guid.Empty)
            .Distinct()];

        Task<IReadOnlyList<NamedLookupDto>> customersTask = customerLookup.GetCustomersAsync(customerIds, cancellationToken);
        Task<IReadOnlyList<NamedLookupDto>> storesTask = storeLookup.GetStoresAsync(storeIds, cancellationToken);
        Task<IReadOnlyList<ProductLookupDto>> productsTask = catalog.GetProductsAsync(productIds, cancellationToken: cancellationToken);

        await Task.WhenAll(customersTask, storesTask, productsTask);

        Dictionary<Guid, string> customers = ToNameMap(await customersTask);
        Dictionary<Guid, string> stores = ToNameMap(await storesTask);
        var products = (await productsTask)
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First());

        return rows.Select(row => ToResponse(row, customers, stores, products)).ToList();
    }

    private static VendorPriceAdminResponse ToResponse(
        VendorPriceRow row,
        IReadOnlyDictionary<Guid, string> customers,
        IReadOnlyDictionary<Guid, string> stores,
        Dictionary<Guid, ProductLookupDto> products)
    {
        string? customerName = row.CustomerId is Guid customerId
            ? customers.GetValueOrDefault(customerId)
            : null;
        string? storeName = row.StoreId is Guid storeId
            ? stores.GetValueOrDefault(storeId)
            : null;
        products.TryGetValue(row.ProductId, out ProductLookupDto? product);
        string productName = product?.Name ?? string.Empty;
        string sku = string.IsNullOrWhiteSpace(row.VendorSku) ? product?.Sku ?? string.Empty : row.VendorSku;
        string vendorProductLabel = string.IsNullOrWhiteSpace(sku)
            ? productName
            : $"{productName} ({sku})".Trim();

        string scopeKind = ResolveScopeKind(row.CustomerId, row.StoreId);

        return new VendorPriceAdminResponse(
            row.Id,
            row.VendorProductId,
            row.MinimumQuantity,
            row.Price,
            row.UnitCost,
            row.ValidFromUtc,
            row.ValidUntilUtc,
            row.ValidUntilUtc,
            row.IsActive,
            row.CreatedAtUtc,
            row.RowVersion is { Length: > 0 } ? Convert.ToBase64String(row.RowVersion) : string.Empty,
            scopeKind,
            row.CustomerId,
            customerName,
            row.StoreId,
            storeName,
            row.CreatedByUserId,
            Named(row.CustomerId, customers),
            Named(row.StoreId, stores),
            row.ProductId == Guid.Empty
                ? null
                : new VendorPriceNamedRef(row.ProductId, productName),
            row.VendorId is Guid vendorId && vendorId != Guid.Empty
                ? new VendorPriceNamedRef(vendorId, row.VendorName ?? string.Empty)
                : null,
            new VendorPriceNamedRef(row.VendorProductId, vendorProductLabel),
            string.IsNullOrWhiteSpace(vendorProductLabel) ? null : vendorProductLabel);
    }

    private static string ResolveScopeKind(Guid? customerId, Guid? storeId)
    {
        if (storeId.HasValue)
        {
            return "store";
        }

        if (customerId.HasValue)
        {
            return "customer";
        }

        return "global";
    }

    private static VendorPriceNamedRef? Named(Guid? id, IReadOnlyDictionary<Guid, string> names)
    {
        if (id is not Guid value || value == Guid.Empty)
        {
            return null;
        }

        return new VendorPriceNamedRef(value, names.GetValueOrDefault(value) ?? string.Empty);
    }

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<NamedLookupDto> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
}
