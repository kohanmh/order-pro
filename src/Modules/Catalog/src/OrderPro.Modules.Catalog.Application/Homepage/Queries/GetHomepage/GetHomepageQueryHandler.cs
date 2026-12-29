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
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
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
    public async Task<Result<IReadOnlyList<HomepageSectionResponse>>> Handle(
        GetHomepageQuery request,
        CancellationToken cancellationToken)
    {
        DateTime now = dateTimeProvider.UtcNow;
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sectionSql =
            """
            SELECT Id, Title, DisplayType, CategoryId, SortOrder, MaxProducts, StartsAtUtc, EndsAtUtc
            FROM [catalog].HomepageSections
            WHERE IsActive = 1
                AND (StartsAtUtc IS NULL OR StartsAtUtc <= @Now)
                AND (EndsAtUtc IS NULL OR EndsAtUtc >= @Now)
            ORDER BY SortOrder ASC, Title ASC, Id ASC;
            """;

        List<SectionRow> sections = (await connection.QueryAsync<SectionRow>(new CommandDefinition(sectionSql, new { Now = now }, cancellationToken: cancellationToken))).AsList();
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
            (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(restrictionSql, new { Ids = sectionIds }, cancellationToken: cancellationToken))).AsList();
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
            (await connection.QueryAsync<CuratedRow>(new CommandDefinition(curatedSql, new { Ids = sectionIds }, cancellationToken: cancellationToken))).AsList();

        const string treeSql = "SELECT Id, ParentId, Slug FROM [catalog].Categories WHERE IsActive = 1";
        List<CategoryTreeRow> tree = (await connection.QueryAsync<CategoryTreeRow>(new CommandDefinition(treeSql, cancellationToken: cancellationToken))).AsList();
        var categoryMap = tree.ToDictionary(x => x.Id);

        var sectionProducts = new Dictionary<Guid, Guid[]>();
        var categorySections = new List<(Guid SectionId, HashSet<Guid> Descendants)>();
        HashSet<Guid> allDescendants = [];
        foreach (SectionRow section in sections)
        {
            CuratedRow[] links = [.. curated.Where(x => x.SectionId == section.Id).OrderBy(x => x.SortOrder)];
            if (links.Length > 0)
            {
                sectionProducts[section.Id] = IdentifierNormalizer.DistinctPreserve([.. links.Select(x => x.ProductId)]);
                continue;
            }

            if (section.CategoryId.HasValue
                && categoryMap.TryGetValue(section.CategoryId.Value, out CategoryTreeRow? category))
            {
                HashSet<Guid> descendants = CatalogProductComposer.Descendants(tree, category.Slug);
                if (descendants.Count == 0)
                {
                    continue;
                }

                categorySections.Add((section.Id, descendants));
                allDescendants.UnionWith(descendants);
            }
        }

        if (allDescendants.Count > 0)
        {
            const string productLinkSql =
                """
                SELECT DISTINCT [ProductId], [CategoryId]
                FROM [catalog].ProductCategories
                WHERE CategoryId IN @Ids
                """;
            List<CategoryProductRow> categoryLinks = [];
            foreach (Guid[] categoryBatch in allDescendants.Chunk(2000))
            {
                categoryLinks.AddRange((await connection.QueryAsync<CategoryProductRow>(
                    new CommandDefinition(
                        productLinkSql,
                        new { Ids = categoryBatch },
                        cancellationToken: cancellationToken))).AsList());
            }
            foreach ((Guid sectionId, HashSet<Guid> descendants) in categorySections)
            {
                Guid[] ids =
                [
                    .. categoryLinks
                        .Where(link => descendants.Contains(link.CategoryId))
                        .Select(link => link.ProductId)
                        .Distinct()
                ];
                if (ids.Length == 0)
                {
                    continue;
                }

                sectionProducts[sectionId] = ids;
            }
        }

        foreach (Guid sectionId in sectionProducts.Keys.ToArray())
        {
            Guid[] ids = sectionProducts[sectionId];

            if (ids.Length == 0)
            {
                continue;
            }

            if (request.VisitorProductIds is not null)
            {
                ids = [.. ids.Where(request.VisitorProductIds.Contains)];
                if (ids.Length == 0)
                {
                    sectionProducts.Remove(sectionId);
                    continue;
                }
            }

            sectionProducts[sectionId] = IdentifierNormalizer.DistinctPreserve(ids);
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

        if (request.StoreId != Guid.Empty)
        {
            Result<Guid[]> eligibleResult = await storefrontPricing.EligibleProductIdsAsync(
                request.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                candidateIds,
                request.VisitorProductIds,
                cancellationToken);
            if (eligibleResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(eligibleResult.Error);
            }

            Guid[] activeProducts = eligibleResult.Value;
            if (activeProducts.Length == 0)
            {
                return Array.Empty<HomepageSectionResponse>();
            }

            HashSet<Guid> activeProductIds = activeProducts.ToHashSet();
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

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            connection,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(allowed.Error);
        }

        CatalogStorefrontContext homepageStorefront = storefront ?? new CatalogStorefrontContext(
            request.CustomerId,
            request.StoreId,
            customerCategories,
            storeCategories);
        var sectionLimits = sections
            .Where(section => sectionProducts.ContainsKey(section.Id))
            .ToDictionary(section => section.Id, section => section.MaxProducts);
        Dictionary<Guid, ProductCardResponse> cardMap = [];
        HashSet<Guid> processedIds = [];
        foreach (Guid[] productBatch in candidateIds.Chunk(100))
        {
            IReadOnlyList<ProductCardRow> rows =
                await CatalogProductComposer.LoadActiveByIdsAsync(connection, productBatch, cancellationToken: cancellationToken);
            rows = [.. rows.Where(row => row.VendorId is Guid owner && owner != Guid.Empty)];
            IReadOnlyList<ProductCardResponse> composed =
                await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken: cancellationToken);
            ProductCardResponse[] accessible = [.. composed.Where(card =>
                UserCategoryScope.Allows(allowed.Value, card.Categories.Select(category => category.Id))
                && (request.StoreId == Guid.Empty || card.Brand is not { IsActive: false }))];
            StoreProductScope storeProducts = StoreProductScope.Empty;
            if (request.StoreId != Guid.Empty && accessible.Length > 0)
            {
                Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
                    request.StoreId, vendorId: null, request.VisitorVendorBranchId,
                    [.. accessible.Select(card => card.Id)], request.VisitorProductIds,
                    cancellationToken);
                if (resolvedScope.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(resolvedScope.Error);
                }

                storeProducts = resolvedScope.Value;
            }
            IReadOnlyList<ProductCardResponse> priced = await storefrontPricing.ApplyAsync(
                accessible,
                homepageStorefront,
                storeProducts,
                request.CustomerId,
                request.StoreId,
                vendorId: null,
                quantities: null,
                cancellationToken);
            if (storefront is not null)
            {
                Result<IReadOnlyList<ProductCardResponse>> stocked = await StorefrontStock.ApplyAsync(
                    inventoryApi, request.StoreId, priced, cancellationToken);
                if (stocked.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(stocked.Error);
                }

                priced = stocked.Value;
            }

            foreach (ProductCardResponse card in priced)
            {
                // Homepage rails hide unavailable cards; zero list/final price is valid
                // (free or fully discounted) and must still appear when in stock.
                if (storefront is not null && card.InStock != true)
                {
                    continue;
                }

                cardMap[card.Id] = card with
                {
                    AccessRequestState = storefront is null
                        ? ProductAccessRequestState.ActivationRequired
                        : ProductAccessRequestState.Active
                };
            }

            processedIds.UnionWith(productBatch);
            if (HomepageCardSelection.AllSectionsFilled(sectionLimits, sectionProducts, cardMap, processedIds))
            {
                break;
            }
        }
        var result = new List<HomepageSectionResponse>();
        foreach (SectionRow section in sections)
        {
            if (!sectionProducts.TryGetValue(section.Id, out Guid[]? ids))
            {
                continue;
            }

            IReadOnlyList<ProductCardResponse> products = HomepageCardSelection.Select(
                ids, section.MaxProducts, cardMap);

            if (products.Count == 0)
            {
                continue;
            }

            result.Add(new HomepageSectionResponse(
                section.Id,
                section.Title,
                section.DisplayType,
                section.MaxProducts,
                section.SortOrder,
                section.StartsAtUtc,
                section.EndsAtUtc,
                products));
        }

        HomepageSectionResponse? amazing = result
            .Where(section => string.Equals(
                section.DisplayType,
                HomepageDisplayType.TimedOffers.ToString(),
                StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(section => section.StartsAtUtc ?? DateTime.MinValue)
            .ThenByDescending(section => section.Id)
            .FirstOrDefault();

        if (amazing is null)
        {
            return result;
        }

        return Result.Success<IReadOnlyList<HomepageSectionResponse>>(
        [
            .. result.Where(section => !string.Equals(
                section.DisplayType,
                HomepageDisplayType.TimedOffers.ToString(),
                StringComparison.OrdinalIgnoreCase)),
            amazing
        ]);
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

    private sealed record CategoryProductRow(Guid ProductId, Guid CategoryId);
}
