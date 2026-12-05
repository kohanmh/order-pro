using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

internal sealed class GetAdminDiscountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogClient catalogClient,
    IPricingClient pricingClient,
    ICustomersClient customersClient)
    : IQueryHandler<GetAdminDiscountQuery, GetAdminDiscountResponse>
{
    public async Task<Result<GetAdminDiscountResponse>> Handle(
        GetAdminDiscountQuery request,
        CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT d.Id, d.Name, d.Code, d.Category, d.ValueKind, d.Value,
                   d.MinimumCartAmount, d.MaximumDiscountAmount, d.MinimumQuantity,
                   d.IsExclusive, d.RequiresCode, d.Priority, d.UsageLimit,
                   d.MaximumDiscountedQuantity, d.QuantityUnit, d.PaymentMethodId,
                   d.StartsAtUtc, d.EndsAtUtc, d.IsActive, d.RowVersion
            FROM [engagement].Discounts AS d
            WHERE d.Id = @Id AND (@Category IS NULL OR d.Category = @Category);

            SELECT p.ProductId AS Id, p.Quantity
            FROM [engagement].DiscountProducts AS p WHERE p.DiscountId = @Id;

            SELECT t.CategoryId AS Id
            FROM [engagement].DiscountCatalogCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerId AS Id
            FROM [engagement].DiscountCustomers AS t WHERE t.DiscountId = @Id;

            SELECT t.CustomerCategoryId AS Id
            FROM [engagement].DiscountCustomerCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.StoreCategoryId AS Id
            FROM [engagement].DiscountStoreCategories AS t WHERE t.DiscountId = @Id;

            SELECT t.VendorId AS Id
            FROM [engagement].DiscountVendors AS t WHERE t.DiscountId = @Id;

            SELECT t.MinQuantity, t.MaxQuantity, t.MinAmount, t.MaxAmount, t.Value,
                   t.MinQuantityNumerator, t.MinQuantityDenominator,
                   t.MaxQuantityNumerator, t.MaxQuantityDenominator
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId = @Id
            ORDER BY t.MinQuantity, t.MinAmount, t.Id;
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        using SqlMapper.GridReader results = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { request.Id, Category = request.Category?.ToString() }, cancellationToken: cancellationToken));

        DiscountAdminDetailDataRow? row = await results.ReadSingleOrDefaultAsync<DiscountAdminDetailDataRow>();
        if (row is null)
        {
            return Result.Failure<GetAdminDiscountResponse>(DiscountErrors.NotFound(request.Id));
        }

        List<DiscountAdminProductRow> productRows = (await results.ReadAsync<DiscountAdminProductRow>()).AsList();
        Guid[] categoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] customerIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] customerCategoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] storeCategoryIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        Guid[] vendorIds = (await results.ReadAsync<DiscountAdminIdRow>()).Select(x => x.Id).ToArray();
        List<GetAdminDiscountTierResponse> tiers =
        [
            .. (await results.ReadAsync<DiscountAdminTierRow>()).Select(ToTierResponse)
        ];

        Guid[] productIds = [.. productRows.Select(x => x.Id).Where(id => id != Guid.Empty).Distinct()];
        Guid[] distinctCategoryIds = [.. categoryIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] distinctVendorIds = [.. vendorIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] distinctCustomerIds = [.. customerIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] distinctCustomerCategoryIds = [.. customerCategoryIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] distinctStoreCategoryIds = [.. storeCategoryIds.Where(id => id != Guid.Empty).Distinct()];

        Task<IReadOnlyList<ProductLookupDto>> productsTask =
            catalogClient.GetProductsAsync(productIds, cancellationToken);
        Task<IReadOnlyList<CatalogCategoryLookupDto>> categoriesTask =
            catalogClient.GetCategoriesAsync(distinctCategoryIds, cancellationToken);
        Task<IReadOnlyList<VendorLookupDto>> vendorsTask =
            pricingClient.GetVendorsAsync(distinctVendorIds, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerNamesTask =
            customersClient.GetCustomerNamesAsync(distinctCustomerIds, request.AccessToken, cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> customerCategoryNamesTask =
            customersClient.GetCustomerCategoryNamesAsync(
                distinctCustomerCategoryIds,
                request.AccessToken,
                cancellationToken);
        Task<IReadOnlyDictionary<Guid, string>> storeCategoryNamesTask =
            customersClient.GetStoreCategoryNamesAsync(
                distinctStoreCategoryIds,
                request.AccessToken,
                cancellationToken);

        await Task.WhenAll(
            productsTask,
            categoriesTask,
            vendorsTask,
            customerNamesTask,
            customerCategoryNamesTask,
            storeCategoryNamesTask);

        Dictionary<Guid, string> productNames = ToNameMap(await productsTask);
        Dictionary<Guid, string> vendorNames = ToNameMap(await vendorsTask);
        IReadOnlyDictionary<Guid, string> customerNames = await customerNamesTask;
        IReadOnlyDictionary<Guid, string> customerCategoryNames = await customerCategoryNamesTask;
        IReadOnlyDictionary<Guid, string> storeCategoryNames = await storeCategoryNamesTask;

        List<GetAdminDiscountNamedRef> categories = ExpandCategoryPaths(await categoriesTask);
        List<GetAdminDiscountProductResponse> products =
        [
            .. productRows.Select(product => new GetAdminDiscountProductResponse(
                product.Id,
                productNames.GetValueOrDefault(product.Id) ?? string.Empty,
                product.Quantity))
        ];
        List<GetAdminDiscountVendorResponse> vendors =
        [
            .. vendorIds.Select(vendorId => new GetAdminDiscountVendorResponse(
                vendorId,
                vendorNames.GetValueOrDefault(vendorId) ?? string.Empty))
        ];

        return new GetAdminDiscountResponse(
            row.Id,
            row.Name,
            row.Code,
            row.Category,
            row.ValueKind,
            row.Value,
            row.MinimumCartAmount,
            row.MaximumDiscountAmount,
            row.MinimumQuantity,
            row.IsExclusive,
            row.RequiresCode,
            row.Priority,
            row.UsageLimit,
            row.MaximumDiscountedQuantity,
            DiscountQuantityUnits.Parse(row.QuantityUnit).ToString(),
            row.PaymentMethodId,
            row.StartsAtUtc,
            row.EndsAtUtc,
            row.IsActive,
            Convert.ToBase64String(row.RowVersion ?? []),
            categories,
            products,
            vendors,
            MapNamed(customerIds, customerNames),
            MapNamed(customerCategoryIds, customerCategoryNames),
            MapNamed(storeCategoryIds, storeCategoryNames),
            tiers);
    }

    private static GetAdminDiscountTierResponse ToTierResponse(DiscountAdminTierRow row) =>
        new(
            row.MinQuantity,
            row.MaxQuantity,
            row.MinAmount,
            row.MaxAmount,
            row.Value,
            CanonicalFraction(row.MinQuantityNumerator, row.MinQuantityDenominator),
            CanonicalFraction(row.MaxQuantityNumerator, row.MaxQuantityDenominator),
            row.MinQuantityNumerator,
            row.MinQuantityDenominator,
            row.MaxQuantityNumerator,
            row.MaxQuantityDenominator);

    private static string? CanonicalFraction(long? numerator, long? denominator) =>
        numerator is { } n && denominator is { } d ? $"{n}/{d}" : null;

    private static List<GetAdminDiscountNamedRef> ExpandCategoryPaths(
        IReadOnlyList<CatalogCategoryLookupDto> lookups)
    {
        var path = new List<GetAdminDiscountNamedRef>();
        var seen = new HashSet<Guid>();

        void Add(Guid? id, string? name)
        {
            if (id is not Guid value || value == Guid.Empty || !seen.Add(value))
            {
                return;
            }

            path.Add(new GetAdminDiscountNamedRef(value, name ?? string.Empty));
        }

        foreach (CatalogCategoryLookupDto leaf in lookups)
        {
            // Root → mid → leaf (سطح یک، دو، سه)
            Add(leaf.Parent?.Parent?.Id, leaf.Parent?.Parent?.Name);
            Add(leaf.Parent?.Id, leaf.Parent?.Name);
            Add(leaf.Id, leaf.Name);
        }

        return path;
    }

    private static GetAdminDiscountNamedRef[] MapNamed(
        IReadOnlyList<Guid> ids,
        IReadOnlyDictionary<Guid, string> names) =>
        [.. ids.Select(id => new GetAdminDiscountNamedRef(
            id,
            names.TryGetValue(id, out string? name) ? name : string.Empty))];

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<ProductLookupDto> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);

    private static Dictionary<Guid, string> ToNameMap(IReadOnlyList<VendorLookupDto> items) =>
        items
            .Where(item => item.Id != Guid.Empty)
            .GroupBy(item => item.Id)
            .ToDictionary(group => group.Key, group => group.First().Name ?? string.Empty);
}

internal sealed class DiscountAdminProductRow
{
    public Guid Id { get; init; }
    public int Quantity { get; init; }
}

internal sealed class DiscountAdminDetailDataRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string ValueKind { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public decimal MinimumCartAmount { get; init; }
    public decimal MaximumDiscountAmount { get; init; }
    public int MinimumQuantity { get; init; }
    public bool IsExclusive { get; init; }
    public bool RequiresCode { get; init; }
    public int Priority { get; init; }
    public int UsageLimit { get; init; }
    public int MaximumDiscountedQuantity { get; init; }
    public string QuantityUnit { get; init; } = string.Empty;
    public Guid? PaymentMethodId { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public bool IsActive { get; init; }
    public byte[] RowVersion { get; init; } = [];
}

internal sealed class DiscountAdminIdRow
{
    public Guid Id { get; init; }
}

internal sealed class DiscountAdminTierRow
{
    public int MinQuantity { get; init; }
    public int MaxQuantity { get; init; }
    public decimal MinAmount { get; init; }
    public decimal MaxAmount { get; init; }
    public decimal Value { get; init; }
    public long? MinQuantityNumerator { get; init; }
    public long? MinQuantityDenominator { get; init; }
    public long? MaxQuantityNumerator { get; init; }
    public long? MaxQuantityDenominator { get; init; }
}
