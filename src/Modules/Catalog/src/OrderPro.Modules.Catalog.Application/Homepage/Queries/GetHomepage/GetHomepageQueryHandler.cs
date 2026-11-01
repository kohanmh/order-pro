using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Homepage;

namespace OrderPro.Modules.Catalog.Application.Homepage.Queries.GetHomepage;

internal sealed class GetHomepageQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider dateTimeProvider,
    IUserProductAccess productAccess,
    IAudienceCategoryLookupClient audienceLookup,
    IVendorListPriceClient vendorListPrices,
    IProductPricePreview pricePreview,
    IStorageProvider storage)
    : IQueryHandler<GetHomepageQuery, IReadOnlyList<HomepageSectionResponse>>
{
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

        Result<IReadOnlyList<Guid>> customerCategories = await audienceLookup.GetAssignedCustomerCategoryIdsAsync(
            request.CustomerId,
            cancellationToken);
        if (customerCategories.IsFailure)
        {
            return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(HomepageSectionErrors.AudienceUnavailable);
        }

        Result<IReadOnlyList<Guid>> storeCategories = await audienceLookup.GetAssignedStoreCategoryIdsAsync(
            request.StoreId,
            cancellationToken);
        if (storeCategories.IsFailure)
        {
            return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(HomepageSectionErrors.AudienceUnavailable);
        }

        if (request.StoreId != Guid.Empty)
        {
            if (request.CustomerId == Guid.Empty)
            {
                return Array.Empty<HomepageSectionResponse>();
            }

            Result<bool> storeAllowed = await audienceLookup.IsActiveStoreForCustomerAsync(
                request.CustomerId,
                request.StoreId,
                cancellationToken);
            if (storeAllowed.IsFailure)
            {
                return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(HomepageSectionErrors.StoreUnavailable);
            }

            if (!storeAllowed.Value)
            {
                return Array.Empty<HomepageSectionResponse>();
            }
        }

        sections = sections
            .Where(section => HomepageDashboardPolicy.AudienceMatches(
                section.Id,
                restrictions,
                request.CustomerId,
                customerCategories.Value,
                storeCategories.Value))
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

        var result = new List<HomepageSectionResponse>();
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

            IReadOnlyList<ProductCardRow> rows =
                await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids);
            IReadOnlyList<ProductCardResponse> composed =
                await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage);
            CatalogStorefrontContext homepageStorefront = new(
                request.CustomerId,
                request.StoreId,
                customerCategories.Value,
                storeCategories.Value);
            composed = await ProductCardVendorPrices.ApplyAsync(
                vendorListPrices,
                composed,
                vendorId: null,
                request.CustomerId,
                request.StoreId,
                cancellationToken);
            composed = await ProductCardDiscounts.ApplyAsync(
                pricePreview,
                composed,
                homepageStorefront,
                request.CustomerId,
                vendorId: null,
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

            var map = composed
                .Where(card => UserCategoryScope.Allows(allowed.Value, card.Categories.Select(category => category.Id)))
                .ToDictionary(x => x.Id);
            var products = new List<ProductCardResponse>();
            foreach (Guid productId in ids)
            {
                if (!map.TryGetValue(productId, out ProductCardResponse? card))
                {
                    continue;
                }

                if (request.StoreId != Guid.Empty)
                {
                    if (card.Brand is { IsActive: false })
                    {
                        continue;
                    }

                    bool priced = card.BasePrice > 0 || card.DiscountedPrice is > 0;
                    if (!priced)
                    {
                        continue;
                    }

                    Result<bool> stock = await audienceLookup.HasPositiveStockAsync(
                        request.StoreId,
                        productId,
                        cancellationToken);
                    if (stock.IsFailure)
                    {
                        return Result.Failure<IReadOnlyList<HomepageSectionResponse>>(HomepageSectionErrors.StockUnavailable);
                    }

                    if (!stock.Value)
                    {
                        continue;
                    }
                }

                products.Add(card);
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
