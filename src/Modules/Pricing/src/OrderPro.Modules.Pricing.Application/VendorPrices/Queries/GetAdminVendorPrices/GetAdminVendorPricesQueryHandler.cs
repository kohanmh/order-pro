using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

internal sealed class GetAdminVendorPricesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerDirectoryApi customerApi,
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
                OR CONVERT(nvarchar(50), p.Price) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), p.VendorProductId) LIKE '%' + @Search + '%'
                OR CONVERT(nvarchar(36), vp.ProductId) LIKE '%' + @Search + '%'
                OR LOWER(v.Name) LIKE '%' + LOWER(@Search) + '%'
                OR LOWER(ISNULL(b.Name, '')) LIKE '%' + LOWER(@Search) + '%'
                OR (@HasProductMatch = 1 AND vp.ProductId IN @ProductIds)
                OR (@HasCustomerMatch = 1 AND p.CustomerId IN @CustomerIds)
                OR (@HasStoreMatch = 1 AND p.StoreId IN @StoreIds)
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
        string? search = searchTerm.Length == 0 ? null : searchTerm;

        Guid[] matchedProductIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> searchProductsTask = catalogApi.SearchProductIdsAsync(search, includeInactive: true, cancellationToken);
            Task<IReadOnlyList<Guid>> searchCustomersTask = customerApi.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> searchStoresTask = customerApi.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(searchProductsTask, searchCustomersTask, searchStoresTask);
            matchedProductIds = [.. (await searchProductsTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await searchCustomersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await searchStoresTask).Where(id => id != Guid.Empty).Distinct()];
        }

        bool hasProductMatch = matchedProductIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        var parameters = new
        {
            Search = search,
            HasProductMatch = hasProductMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            ProductIds = hasProductMatch ? matchedProductIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty],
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

        Task<IReadOnlyDictionary<Guid, string>> customersTask =
            customerApi.GetCustomerNamesAsync(customerIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storesTask =
            customerApi.GetStoreNamesAsync(storeIds, cancellationToken);
        Task<IReadOnlyList<CatalogProductLookupItem>> productsTask =
            catalogApi.LookupProductsAsync(productIds, cancellationToken);
        await Task.WhenAll(customersTask, storesTask, productsTask);

        Dictionary<Guid, string> customers = new(await customersTask);
        Dictionary<Guid, string> stores = new(await storesTask);
        Dictionary<Guid, string> products = ToNameMap(await productsTask);

        return new PaginatedResult<VendorPriceAdminResponse>(
            [.. VendorPriceAdminMapping.ToResponses(rows, customers, stores, products)],
            page,
            pageSize,
            totalCount);
    }

    private static Guid? EmptyToNull(Guid? value) =>
        value is Guid id && id != Guid.Empty ? id : null;

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<CatalogProductLookupItem> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name);
}
