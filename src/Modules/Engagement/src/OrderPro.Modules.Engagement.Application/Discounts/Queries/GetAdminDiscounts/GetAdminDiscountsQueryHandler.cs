using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Application.Abstractions.Targeting;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalogClient,
    ICustomersClient customersClient,
    IPricingClient pricingClient)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<DiscountAdminResponse>>
{
    public async Task<Result<PaginatedResult<DiscountAdminResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, Category = request.Category?.ToString() });

        const string dataSql =
            """
            SELECT d.Id, d.Name, d.Code, d.RequiresCode, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.PaymentMethodId, d.QuantityUnit,
                   d.MinimumQuantity, d.IsExclusive, d.IsActive, d.StartsAtUtc, d.EndsAtUtc, d.Priority,
                   d.UsageLimit, d.UsageCount, d.ReservedUsageCount, d.MaximumDiscountedQuantity,
                   d.DiscountedQuantity, d.ReservedDiscountedQuantity,
                   d.OutsourceId, d.OutsourceProductDiscountGroupId, d.CreatedAtUtc, d.RowVersion
            FROM [engagement].Discounts AS d
            WHERE
                (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
            ORDER BY d.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<DiscountDataRow> rows = (await connection.QueryAsync<DiscountDataRow>(
            dataSql,
            new
            {
                Search = term,
                Category = request.Category?.ToString(),
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            })).AsList();

        IReadOnlyList<DiscountAdminResponse> items = await MapAsync(
            connection,
            rows,
            catalogClient,
            customersClient,
            pricingClient,
            request.AccessToken,
            cancellationToken);
        return new PaginatedResult<DiscountAdminResponse>(items.ToList(), page, pageSize, totalCount);
    }

    internal static async Task<IReadOnlyList<DiscountAdminResponse>> MapAsync(
        DbConnection connection,
        IReadOnlyList<DiscountDataRow> rows,
        ICatalogClient catalog,
        ICustomersClient customers,
        IPricingClient pricing,
        string accessToken,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        Guid[] discountIds = [.. rows.Select(x => x.Id)];
        List<DiscountTierDataRow> tiers = await DiscountSchemeLoader.LoadTiersAsync(connection, discountIds);
        ILookup<Guid, DiscountTierDataRow> byDiscount = tiers.ToLookup(x => x.DiscountId);
        IReadOnlyDictionary<Guid, DiscountTargetSets> targets =
            await DiscountSchemeLoader.LoadTargetSetsAsync(connection, discountIds);

        Guid[] productIds = [.. targets.Values.SelectMany(set => set.ProductIds).Distinct()];
        IReadOnlyList<ProductLookupDto> catalogProducts =
            await catalog.GetProductsAsync(productIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> productNames = catalogProducts
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

        Guid[] categoryIds = [.. targets.Values.SelectMany(set => set.CategoryIds).Distinct()];
        IReadOnlyDictionary<Guid, string> categoryNames =
            await catalog.GetCategoryNamesAsync(categoryIds, cancellationToken);

        Guid[] customerIds = [.. targets.Values.SelectMany(set => set.CustomerIds).Distinct()];
        IReadOnlyDictionary<Guid, string> customerNames =
            await customers.GetCustomerNamesAsync(customerIds, accessToken, cancellationToken);

        Guid[] customerCategoryIds =
            [.. targets.Values.SelectMany(set => set.CustomerCategoryIds).Distinct()];
        IReadOnlyDictionary<Guid, string> customerCategoryNames =
            await customers.GetCustomerCategoryNamesAsync(
                customerCategoryIds,
                accessToken,
                cancellationToken);

        Guid[] storeCategoryIds = [.. targets.Values.SelectMany(set => set.StoreCategoryIds).Distinct()];
        IReadOnlyDictionary<Guid, string> storeCategoryNames =
            await customers.GetStoreCategoryNamesAsync(storeCategoryIds, accessToken, cancellationToken);

        Guid[] vendorIds = [.. targets.Values.SelectMany(set => set.VendorIds).Distinct()];
        IReadOnlyList<VendorLookupDto> pricingVendors =
            await pricing.GetVendorsAsync(vendorIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> vendorNames = pricingVendors
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

        return rows
            .Select(row => DiscountAdminMapping.ToResponse(
                row,
                byDiscount[row.Id].ToArray(),
                targets[row.Id],
                productNames,
                categoryNames,
                customerNames,
                customerCategoryNames,
                storeCategoryNames,
                vendorNames))
            .ToArray();
    }
}
