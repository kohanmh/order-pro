using OrderPro.Modules.Engagement.Domain.Discounts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Catalog;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Application.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;

internal sealed class GetAdminDiscountQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage,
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
                   d.MaximumDiscountedQuantity, d.PaymentMethodId,
                   d.StartsAtUtc, d.EndsAtUtc, d.IsActive, d.RowVersion, d.ComboRulesJson,
                   d.ImagePath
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

            SELECT t.Id, t.MinQuantity, t.MaxQuantity,
                   t.RewardKind, t.PercentValue AS [Percent], t.FixedAmount,
                   t.TierOrder, t.MinCartons, t.MaxCartons, t.MinAmount, t.MaxAmount,
                   t.RewardScope, t.MinDistinctProducts, t.MaxDistinctProducts
            FROM [engagement].DiscountTiers AS t
            WHERE t.DiscountId = @Id
            ORDER BY t.TierOrder, t.Id;

            SELECT o.Id, o.TierId, o.SortOrder, o.Title
            FROM [engagement].DiscountTierGiftOptions AS o
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId = @Id
            ORDER BY o.SortOrder, o.Id;

            SELECT i.OptionId, i.ProductId AS Id, i.Quantity, i.Unit
            FROM [engagement].DiscountTierGiftOptionItems AS i
            INNER JOIN [engagement].DiscountTierGiftOptions AS o ON o.Id = i.OptionId
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = o.TierId
            WHERE t.DiscountId = @Id
            ORDER BY i.Id;

            SELECT p.DiscountTierId, p.ProductId AS Id, p.MinQuantity, p.MaxQuantity, p.IsRequired
            FROM [engagement].DiscountTierProducts AS p
            INNER JOIN [engagement].DiscountTiers AS t ON t.Id = p.DiscountTierId
            WHERE t.DiscountId = @Id
            ORDER BY p.DiscountTierId, p.ProductId;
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
        List<DiscountAdminTierRow> tierRows = (await results.ReadAsync<DiscountAdminTierRow>()).AsList();
        List<DiscountAdminGiftOptionRow> optionRows = (await results.ReadAsync<DiscountAdminGiftOptionRow>()).AsList();
        List<DiscountAdminGiftItemRow> itemRows = (await results.ReadAsync<DiscountAdminGiftItemRow>()).AsList();
        List<DiscountAdminTierProductRow> tierProductRows = (await results.ReadAsync<DiscountAdminTierProductRow>()).AsList();

        Guid[] productIds =
        [
            .. productRows.Select(x => x.Id)
                .Concat(itemRows.Select(item => item.Id))
                .Concat(tierProductRows.Select(item => item.Id))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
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
        List<GetAdminDiscountTierResponse> tiers = ToTierResponses(tierRows, optionRows, itemRows, tierProductRows, productNames);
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

        if (!TryMapComboRules(row.ComboRulesJson, out ComboDiscountRules? comboRules))
        {
            return Result.Failure<GetAdminDiscountResponse>(DiscountErrors.InvalidComboRules);
        }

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
            tiers,
            comboRules,
            DiscountImagePlanner.ToPublicOrNull(storage, row.ImagePath));
    }

    internal static bool TryMapComboRules(string? json, out ComboDiscountRules? comboRules)
    {
        comboRules = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return true;
        }

        try
        {
            comboRules = System.Text.Json.JsonSerializer.Deserialize<ComboDiscountRules>(json);
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private static List<GetAdminDiscountTierResponse> ToTierResponses(
        IReadOnlyList<DiscountAdminTierRow> tiers,
        IReadOnlyList<DiscountAdminGiftOptionRow> options,
        IReadOnlyList<DiscountAdminGiftItemRow> items,
        IReadOnlyList<DiscountAdminTierProductRow> tierProducts,
        IReadOnlyDictionary<Guid, string> productNames) =>
        tiers.Select(tier => new GetAdminDiscountTierResponse(
            tier.Id,
            tier.MinQuantity,
            tier.MaxQuantity,
            tier.RewardKind,
            tier.Percent,
            tier.FixedAmount,
            options.Where(option => option.TierId == tier.Id)
                .Select(option => new GetAdminDiscountGiftOptionResponse(
                    option.Id,
                    items.Where(item => item.OptionId == option.Id)
                        .Select(item => new GetAdminDiscountGiftItemResponse(
                            item.Id,
                            productNames.GetValueOrDefault(item.Id) ?? string.Empty,
                            item.Quantity,
                            item.Unit))
                        .ToArray(),
                    option.Title))
                .ToArray(),
            tier.TierOrder,
            "Stepped",
            tier.MinQuantity,
            tier.MaxQuantity,
            tierProducts.Where(product => product.DiscountTierId == tier.Id)
                .Select(product => new GetAdminDiscountProductResponse(
                    product.Id,
                    productNames.GetValueOrDefault(product.Id) ?? string.Empty,
                    0))
                .ToArray(),
            tier.MinDistinctProducts,
            tier.MaxDistinctProducts,
            tier.MinCartons,
            tier.MaxCartons,
            tier.MinAmount,
            tier.MaxAmount,
            tier.RewardScope == 1 ? "AllPresentTierProducts" : "QualifiedProducts",
            tierProducts.Where(product => product.DiscountTierId == tier.Id)
                .Select(product => new GetAdminDiscountTierProductResponse(
                    product.Id,
                    product.MinQuantity,
                    product.MaxQuantity,
                    product.IsRequired))
                .ToArray())).ToList();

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
    public string? ComboRulesJson { get; init; }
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
    public Guid? PaymentMethodId { get; init; }
    public DateTime? StartsAtUtc { get; init; }
    public DateTime? EndsAtUtc { get; init; }
    public bool IsActive { get; init; }
    public byte[] RowVersion { get; init; } = [];
    public string? ImagePath { get; init; }
}

internal sealed class DiscountAdminIdRow
{
    public Guid Id { get; init; }
}

internal sealed class DiscountAdminTierRow
{
    public Guid Id { get; init; }
    public int? MinQuantity { get; init; }
    public int? MaxQuantity { get; init; }
    public string RewardKind { get; init; } = "";
    public decimal? Percent { get; init; }
    public decimal? FixedAmount { get; init; }
    public int TierOrder { get; init; }
    public decimal? MinCartons { get; init; }
    public decimal? MaxCartons { get; init; }
    public long? MinAmount { get; init; }
    public long? MaxAmount { get; init; }
    public byte RewardScope { get; init; }
    public int? MinDistinctProducts { get; init; }
    public int? MaxDistinctProducts { get; init; }
}

internal sealed class DiscountAdminTierProductRow
{
    public Guid DiscountTierId { get; init; }
    public Guid Id { get; init; }
    public int? MinQuantity { get; init; }
    public int? MaxQuantity { get; init; }
    public bool IsRequired { get; init; }
}

internal sealed class DiscountAdminGiftOptionRow
{
    public Guid Id { get; init; }
    public Guid TierId { get; init; }
    public int SortOrder { get; init; }
    public string Title { get; init; } = "";
}

internal sealed class DiscountAdminGiftItemRow
{
    public Guid OptionId { get; init; }
    public Guid Id { get; init; }
    public int Quantity { get; init; }
    public string Unit { get; init; } = "";
}
