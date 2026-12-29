using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Text.Json.Serialization;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

public sealed record ProductEffectiveTaxResponse(
    Guid Id,
    string Name,
    decimal Percent,
    string Source,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    Guid? CategoryId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    string? CategoryName);

internal sealed record ProductTaxInput(Guid ProductId, Guid? TaxRateId, IReadOnlyCollection<Guid> CategoryIds);

internal static class ProductEffectiveTaxLoader
{
    private const int MaxCategoryDepth = 32;

    public static async Task<Dictionary<Guid, ProductEffectiveTaxResponse>> LoadAsync(
        IAdminProductQueryRepository repository,
        IReadOnlyCollection<ProductTaxInput> products,
        CancellationToken cancellationToken = default)
    {
        if (products.Count == 0)
        {
            return [];
        }

        Guid[] categoryIds = [.. products.SelectMany(x => x.CategoryIds).Distinct()];
        Dictionary<Guid, TaxCategoryNode> categories = categoryIds.Length == 0
            ? []
            : (await repository.LoadTaxCategoryChainAsync(categoryIds, MaxCategoryDepth, cancellationToken)).ToDictionary(x => x.Id);

        var taxRates = (await repository.LoadAdminTaxRatesAsync(cancellationToken)).ToDictionary(x => x.Id);

        var result = new Dictionary<Guid, ProductEffectiveTaxResponse>();
        foreach (ProductTaxInput product in products)
        {
            EffectiveTaxRate? effective = TaxPolicy.Resolve(product.TaxRateId, product.CategoryIds, categories, taxRates);
            if (effective is not null)
            {
                result[product.ProductId] = new ProductEffectiveTaxResponse(
                    effective.Rate.Id,
                    effective.Rate.Name,
                    effective.Rate.Percent,
                    effective.Source.ToString(),
                    effective.Category?.Id,
                    effective.Category?.Name);
            }
        }

        return result;
    }
}
