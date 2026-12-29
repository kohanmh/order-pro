using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

internal static class ProductDiscountFactsReader
{
    internal static async Task<Result<IReadOnlyList<ProductDiscountFactsResponse>>> ReadManyAsync(
        IProductDiscountQueryRepository repository,
        IProductCardQueryRepository productCards,
        IUserProductAccess productAccess,
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken)
    {
        Guid[] ids = productIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length is 0 or > 100)
        {
            return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.InvalidProductIds);
        }

        var products = (await repository.LoadDiscountProductsAsync(ids, cancellationToken)).ToList();
        var byId = products.ToDictionary(product => product.Id);

        var links = (await repository.LoadProductCategoriesAsync(ids, cancellationToken)).ToList();
        ILookup<Guid, Guid> categoriesByProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            productCards,
            userId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(allowed.Error);
        }

        var categoryMap = (await repository.LoadTaxCategoriesAsync(cancellationToken)).ToDictionary(node => node.Id);

        var taxMap = (await repository.LoadActiveTaxRatesAsync(cancellationToken)).ToDictionary(rate => rate.Id);

        Guid[] allCategoryIds = links.Select(link => link.CategoryId).Distinct().ToArray();
        List<MethodRow> restrictions = [];
        if (allCategoryIds.Length > 0)
        {
            restrictions = (await repository.LoadMethodRestrictionsAsync(allCategoryIds, cancellationToken)).ToList();
        }

        var responses = new List<ProductDiscountFactsResponse>(ids.Length);
        foreach (Guid id in ids)
        {
            if (!byId.TryGetValue(id, out ProductFactsRow? product))
            {
                return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.NotFound(id));
            }

            Guid[] categoryIds = categoriesByProduct[id].ToArray();
            if (!UserCategoryScope.Allows(allowed.Value, categoryIds))
            {
                return Result.Failure<IReadOnlyList<ProductDiscountFactsResponse>>(ProductErrors.CategoryNotPermitted);
            }

            decimal taxPercent = TaxPolicy.Resolve(product.TaxRateId, categoryIds, categoryMap, taxMap)?.Rate.Percent ?? 0m;
            responses.Add(new ProductDiscountFactsResponse(
                product.Id,
                product.Name,
                product.Sku,
                product.Unit,
                product.MinOrderQuantity,
                product.MaxOrderQuantity,
                product.PackSize,
                product.PiecesPerCarton,
                taxPercent,
                categoryIds,
                Intersect(categoryIds, restrictions, "Payment"),
                Intersect(categoryIds, restrictions, "Delivery"),
                product.VendorId ?? Guid.Empty));
        }

        return responses;
    }

    /// <summary>
    /// Lightweight bulk scope check: returns the subset of <paramref name="productIds"/>
    /// (input order preserved) that exists, is active, and is permitted for the user
    /// under the same <see cref="UserCategoryScope"/> policy as the full facts read.
    /// Unlike <see cref="ReadManyAsync"/> it never fails the whole batch for one
    /// ineligible product; identity/scope failures still fail closed.
    /// </summary>
    internal static async Task<Result<IReadOnlyList<Guid>>> ReadPermittedIdsAsync(
        IProductDiscountQueryRepository repository,
        IProductCardQueryRepository productCards,
        IUserProductAccess productAccess,
        IReadOnlyList<Guid> productIds,
        Guid userId,
        CancellationToken cancellationToken)
    {
        Guid[] ids = productIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        var activeIds = (await repository.LoadPermittedCandidatesAsync(ids, cancellationToken)).ToList();
        var active = activeIds.ToHashSet();

        var links = (await repository.LoadProductCategoriesAsync(ids, cancellationToken)).ToList();
        ILookup<Guid, Guid> categoriesByProduct = links.ToLookup(link => link.ProductId, link => link.CategoryId);

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            productCards,
            userId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Guid>>(allowed.Error);
        }

        return Result.Success<IReadOnlyList<Guid>>(
        [
            .. ids.Where(id => active.Contains(id)
                && UserCategoryScope.Allows(allowed.Value, categoriesByProduct[id].ToArray()))
        ]);
    }

    private static Guid[]? Intersect(
        IReadOnlyList<Guid> categories,
        IReadOnlyList<MethodRow> rows,
        string kind)
    {
        HashSet<Guid>? allowed = null;
        foreach (Guid category in categories)
        {
            var values = rows
                .Where(row => row.CategoryId == category && row.Kind == kind)
                .Select(row => row.MethodId)
                .ToHashSet();
            if (values.Count == 0)
            {
                continue;
            }

            allowed = allowed is null ? values : new HashSet<Guid>(allowed.Intersect(values));
        }

        return allowed?.Order().ToArray();
    }

    internal sealed record ProductFactsRow(
        Guid Id,
        string Name,
        string Sku,
        string Unit,
        int MinOrderQuantity,
        int MaxOrderQuantity,
        int PackSize,
        int PiecesPerCarton,
        Guid? TaxRateId,
        Guid? VendorId);

    internal sealed record CategoryLinkRow(Guid ProductId, Guid CategoryId);

    internal sealed record MethodRow(Guid CategoryId, string Kind, Guid MethodId);
}
