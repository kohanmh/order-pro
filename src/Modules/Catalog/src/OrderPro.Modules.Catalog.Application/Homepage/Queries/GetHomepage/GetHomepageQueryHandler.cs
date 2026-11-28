using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Catalog.Domain.HomepageSections;
using OrderPro.Modules.Catalog.Domain.HomepageSections.HomepageAudienceRestrictions;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

internal sealed class GetHomepageQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    IUserProductAccess productAccess,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IStorageProvider storage)
    : IQueryHandler<GetHomepageQuery, IReadOnlyList<HomepageSectionResponse>>
{
    private const int BatchSize = 500;

    public async Task<Result<IReadOnlyList<HomepageSectionResponse>>> Handle(
        GetHomepageQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sectionSql =
            """
            SELECT Id, Title, DisplayType, CategoryId, SortOrder, MaxProducts, StartsAtUtc, EndsAtUtc
            FROM [catalog].HomepageSections
            WHERE IsActive = 1
                AND (StartsAtUtc IS NULL OR StartsAtUtc <= @Now)
                AND (EndsAtUtc IS NULL OR EndsAtUtc >= @Now)
            ORDER BY SortOrder ASC, Title ASC, Id ASC;
            """;

        List<SectionRow> sections = (await connection.QueryAsync<SectionRow>(sectionSql, new { Now = now })).AsList();
        if (sections.Count == 0)
        {
            return Array.Empty<HomepageSectionResponse>();
        }

        Guid[] sectionIds = [.. sections.Select(x => x.Id)];
        const string restrictionSql =
            """
            SELECT SectionId, Kind, AudienceId
            FROM [catalog].HomepageAudienceRestrictions
            WHERE SectionId IN @Ids
            """;
        List<RestrictionRow> restrictionRows =
            (await connection.QueryAsync<RestrictionRow>(restrictionSql, new { Ids = sectionIds })).AsList();
        HomepageAudienceRestriction[] restrictions = restrictionRows
            .Select(x => Enum.TryParse<HomepageAudienceKind>(x.Kind, true, out HomepageAudienceKind kind)
                ? HomepageAudienceRestriction.Create(x.SectionId, kind, x.AudienceId)
                : null)
            .Where(x => x is not null)
            .Select(x => x!)
            .ToArray();

        CatalogStorefrontContext? storefront = null;
        IReadOnlyList<Guid> customerCategories;
        IReadOnlyList<Guid> storeCategories;
        if (request.StoreId == Guid.Empty)
        {
            customerCategories = await customerApi.GetAssignedCustomerCategoryIdsAsync(
                request.CustomerId,
                cancellationToken);
            storeCategories = [];
        }
        else
        {
            if (request.CustomerId == Guid.Empty)
            {
                return Array.Empty<HomepageSectionResponse>();
            }

            Result<CatalogStorefrontContext?> storefrontResult = await CatalogStorefrontScope.ResolveAsync(
                customerApi,
                request.UserId,
                request.CustomerId,
                request.StoreId,
                cancellationToken);
            if (storefrontResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(HomepageSectionErrors.StoreUnavailable);
            }

            storefront = storefrontResult.Value;
            if (storefront is null)
            {
                return Array.Empty<HomepageSectionResponse>();
            }

            customerCategories = storefront.CustomerCategoryIds;
            storeCategories = storefront.StoreCategoryIds;
        }

        sections = sections
            .Where(section => HomepageDashboardPolicy.AudienceMatches(
                section.Id,
                restrictions,
                request.CustomerId,
                customerCategories,
                storeCategories))
            .ToList();
        if (sections.Count == 0)
        {
            return Array.Empty<HomepageSectionResponse>();
        }

        sectionIds = [.. sections.Select(x => x.Id)];
        const string curatedSql =
            """
            SELECT SectionId, ProductId, SortOrder
            FROM [catalog].HomepageSectionProducts
            WHERE SectionId IN @Ids
            """;
        List<CuratedRow> curated =
            (await connection.QueryAsync<CuratedRow>(curatedSql, new { Ids = sectionIds })).AsList();

        const string treeSql = "SELECT Id, ParentId, Slug FROM [catalog].Categories WHERE IsActive = 1";
        List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(treeSql)).AsList();
        var categoryMap = tree.ToDictionary(x => x.Id);

        var sectionProducts = new Dictionary<Guid, Guid[]>();
        foreach (SectionRow section in sections)
        {
            CuratedRow[] links = [.. curated.Where(x => x.SectionId == section.Id).OrderBy(x => x.SortOrder)];
            Guid[] ids;
            if (links.Length > 0)
            {
                ids = [.. links.Select(x => x.ProductId)];
            }
            else if (section.CategoryId.HasValue
                && categoryMap.TryGetValue(section.CategoryId.Value, out CategoryTreeRow? category))
            {
                HashSet<Guid> descendants = CatalogProductComposer.Descendants(tree, category.Slug);
                if (descendants.Count == 0)
                {
                    continue;
                }

                const string productLinkSql =
                    """
                    SELECT DISTINCT [ProductId]
                    FROM [catalog].ProductCategories
                    WHERE CategoryId IN @Ids
                    """;
                ids = (await connection.QueryAsync<Guid>(productLinkSql, new { Ids = descendants.ToArray() }))
                    .AsList()
                    .ToArray();
            }
            else
            {
                ids = [];
            }

            if (ids.Length == 0)
            {
                continue;
            }

            if (request.VisitorProductIds is not null)
            {
                ids = [.. ids.Where(request.VisitorProductIds.Contains)];
                if (ids.Length == 0)
                {
                    continue;
                }
            }

            sectionProducts[section.Id] = IdentifierNormalizer.DistinctPreserve(ids);
        }

        if (sectionProducts.Count == 0)
        {
            return Array.Empty<HomepageSectionResponse>();
        }

        Guid[] candidateIds = IdentifierNormalizer.DistinctPreserve(
            sections
                .Where(section => sectionProducts.ContainsKey(section.Id))
                .SelectMany(section => sectionProducts[section.Id])
                .ToArray());

        StoreProductScope storeProducts = StoreProductScope.Empty;
        if (request.StoreId != Guid.Empty)
        {
            storeProducts = await storefrontPricing.ResolveScopeAsync(
                request.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                candidateIds,
                request.VisitorProductIds,
                cancellationToken);
            if (storeProducts.ProductIds.Length == 0)
            {
                return Array.Empty<HomepageSectionResponse>();
            }

            HashSet<Guid> activeProductIds = storeProducts.ProductIds.ToHashSet();
            foreach (Guid sectionId in sectionProducts.Keys.ToArray())
            {
                Guid[] scopedIds = [.. sectionProducts[sectionId].Where(activeProductIds.Contains)];
                if (scopedIds.Length == 0)
                {
                    sectionProducts.Remove(sectionId);
                    continue;
                }

                sectionProducts[sectionId] = scopedIds;
            }

            candidateIds = [.. candidateIds.Where(activeProductIds.Contains)];
            if (candidateIds.Length == 0 || sectionProducts.Count == 0)
            {
                return Array.Empty<HomepageSectionResponse>();
            }
        }

        List<ProductCardResponse> composedProducts = new(candidateIds.Length);
        foreach (Guid[] productBatch in candidateIds.Chunk(BatchSize))
        {
            IReadOnlyList<ProductCardRow> rows =
                await CatalogProductComposer.LoadActiveByIdsAsync(connection, productBatch);
            composedProducts.AddRange(
                await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage));
        }

        CatalogStorefrontContext homepageStorefront = storefront ?? new CatalogStorefrontContext(
            request.CustomerId,
            request.StoreId,
            customerCategories,
            storeCategories);
        IReadOnlyList<ProductCardResponse> composed = await storefrontPricing.ApplyAsync(
            composedProducts,
            homepageStorefront,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            vendorId: null,
            quantities: null,
            cancellationToken);

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(allowed.Error);
        }

        IReadOnlyDictionary<Guid, bool> stockByProduct = new Dictionary<Guid, bool>();
        if (request.StoreId != Guid.Empty)
        {
            stockByProduct = await inventoryApi.GetPositiveStockMapAsync(
                request.StoreId,
                StoreBranchProductResolver.AvailabilityScopes(storeProducts, candidateIds),
                cancellationToken);
        }

        var cardMap = composed
            .Where(card => UserCategoryScope.Allows(allowed.Value, card.Categories.Select(category => category.Id)))
            .ToDictionary(card => card.Id);
        var result = new List<HomepageSectionResponse>();
        foreach (SectionRow section in sections)
        {
            if (!sectionProducts.TryGetValue(section.Id, out Guid[]? ids))
            {
                continue;
            }

            var products = new List<ProductCardResponse>();
            foreach (Guid productId in ids)
            {
                if (!cardMap.TryGetValue(productId, out ProductCardResponse? card))
                {
                    continue;
                }

                if (request.StoreId != Guid.Empty)
                {
                    if (card.Brand is { IsActive: false })
                    {
                        continue;
                    }

                    bool priced = card.BasePrice > 0 || card.FinalPrice > 0;
                    if (!priced || !stockByProduct.GetValueOrDefault(productId))
                    {
                        continue;
                    }
                }

                products.Add(card with
                {
                    InStock = request.StoreId == Guid.Empty ? card.InStock : true
                });
                if (products.Count >= section.MaxProducts)
                {
                    break;
                }
            }

            if (products.Count == 0)
            {
                continue;
            }

            result.Add(new HomepageSectionResponse(
                section.Id,
                section.Title,
                section.DisplayType,
                section.SortOrder,
                section.StartsAtUtc,
                section.EndsAtUtc,
                products));
        }

        return result;
    }

    private sealed record SectionRow(
        Guid Id,
        string Title,
        string DisplayType,
        Guid? CategoryId,
        int SortOrder,
        int MaxProducts,
        DateTime? StartsAtUtc,
        DateTime? EndsAtUtc);

    private sealed record RestrictionRow(Guid SectionId, string Kind, Guid AudienceId);

    private sealed record CuratedRow(Guid SectionId, Guid ProductId, int SortOrder);
}
