using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Abstractions.Customers;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed class GetAdminVendorPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerLookupClient customerLookup,
    IStoreLookupClient storeLookup,
    ICatalogApi catalogApi)
    : IQueryHandler<GetAdminVendorPricesQuery, PaginatedResult<VendorPriceAdminResponse>>
{
    private const string FromAndWhere =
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
                OR LOWER(ISNULL(b.Name, '')) LIKE '%' + LOWER(@Search) + '%'
            )
        """;

    public async Task<Result<PaginatedResult<VendorPriceAdminResponse>>> Handle(
        GetAdminVendorPricesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string searchTerm) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        var parameters = new
        {
            Search = searchTerm,
            VendorId = EmptyToNull(request.VendorId),
            BranchId = EmptyToNull(request.BranchId),
            VendorProductId = EmptyToNull(request.VendorProductId),
            CustomerId = EmptyToNull(request.CustomerId),
            StoreId = EmptyToNull(request.StoreId),
            request.IsActive,
            request.ValidFromUtc,
            request.ValidToUtc,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {FromAndWhere};",
            parameters, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                p.[Id] AS {nameof(PriceRow.Id)},
                p.[VendorProductId] AS {nameof(PriceRow.VendorProductId)},
                p.[CustomerId] AS {nameof(PriceRow.CustomerId)},
                p.[StoreId] AS {nameof(PriceRow.StoreId)},
                p.[MinimumQuantity] AS {nameof(PriceRow.MinimumQuantity)},
                p.[Price] AS {nameof(PriceRow.Price)},
                p.[UnitCost] AS {nameof(PriceRow.UnitCost)},
                p.[ValidFromUtc] AS {nameof(PriceRow.ValidFromUtc)},
                p.[ValidUntilUtc] AS {nameof(PriceRow.ValidUntilUtc)},
                p.[IsActive] AS {nameof(PriceRow.IsActive)},
                p.[CreatedAtUtc] AS {nameof(PriceRow.CreatedAtUtc)},
                p.[RowVersion] AS {nameof(PriceRow.RowVersion)},
                vp.[ProductId] AS {nameof(PriceRow.ProductId)},
                b.[Id] AS {nameof(PriceRow.VendorBranchId)},
                b.[Name] AS {nameof(PriceRow.VendorBranchName)},
                v.[Id] AS {nameof(PriceRow.VendorId)},
                v.[Name] AS {nameof(PriceRow.VendorName)}
            {FromAndWhere}
            ORDER BY p.ValidFromUtc DESC, p.MinimumQuantity DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PriceRow> rows = (await connection.QueryAsync<PriceRow>(new CommandDefinition(dataSql, parameters, cancellationToken: cancellationToken))).AsList();

        Guid[] customerIds =
        [
            .. rows
                .Select(row => row.CustomerId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] storeIds =
        [
            .. rows
                .Select(row => row.StoreId)
                .Where(id => id is Guid value && value != Guid.Empty)
                .Select(id => id!.Value)
                .Distinct()
        ];
        Guid[] productIds =
        [
            .. rows
                .Select(row => row.ProductId)
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];

        Task<IReadOnlyList<NamedLookupDto>> customersTask =
            customerLookup.GetCustomersAsync(customerIds, cancellationToken);
        Task<IReadOnlyList<NamedLookupDto>> storesTask =
            storeLookup.GetStoresAsync(storeIds, cancellationToken);
        Task<IReadOnlyList<CatalogProductLookupItem>> productsTask =
            catalogApi.LookupProductsAsync(productIds, cancellationToken);
        await Task.WhenAll(customersTask, storesTask, productsTask);

        Dictionary<Guid, string> customers = ToNameMap(await customersTask);
        Dictionary<Guid, string> stores = ToNameMap(await storesTask);
        Dictionary<Guid, string> products = ToNameMap(await productsTask);

        return new PaginatedResult<VendorPriceAdminResponse>(
            [.. VendorPriceAdminMapping.ToResponses(rows, customers, stores, products)],
            page,
            pageSize,
            totalCount);
    }

    private static Guid? EmptyToNull(Guid? value) =>
        value is Guid id && id != Guid.Empty ? id : null;

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<NamedLookupDto> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<CatalogProductLookupItem> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
}
