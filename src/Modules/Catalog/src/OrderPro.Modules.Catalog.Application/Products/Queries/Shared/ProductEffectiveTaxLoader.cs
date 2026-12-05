using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.TaxRates;
using System.Data.Common;
using System.Text.Json.Serialization;
using Dapper;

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
        DbConnection connection,
        IReadOnlyCollection<ProductTaxInput> products,
        CancellationToken cancellationToken = default)
    {
        if (products.Count == 0)
        {
            return [];
        }

        Guid[] categoryIds = [.. products.SelectMany(x => x.CategoryIds).Distinct()];
        Dictionary<Guid, TaxCategoryNode> categories = [];
        if (categoryIds.Length > 0)
        {
            const string categorySql =
                """
                WITH chain AS (
                    SELECT c.Id, c.Name, c.ParentId, c.TaxRateId, c.IsActive, 0 AS Level
                    FROM [catalog].Categories AS c
                    WHERE c.Id IN @Ids
                    UNION ALL
                    SELECT parent.Id, parent.Name, parent.ParentId, parent.TaxRateId, parent.IsActive, chain.Level + 1
                    FROM [catalog].Categories AS parent
                    INNER JOIN chain ON parent.Id = chain.ParentId
                    WHERE chain.Level < @MaxDepth
                )
                SELECT DISTINCT Id, Name, ParentId, TaxRateId, IsActive
                FROM chain;
                """;

            IEnumerable<TaxCategoryNode> rows = await connection.QueryAsync<TaxCategoryNode>(new CommandDefinition(
                categorySql,
                new { Ids = categoryIds, MaxDepth = MaxCategoryDepth }, cancellationToken: cancellationToken));
            categories = rows.ToDictionary(x => x.Id);
        }

        const string taxSql =
            """
            SELECT [Id], [Name], [Percent], [IsDefault], [IsActive], [CreatedAtUtc]
            FROM [catalog].TaxRates
            WHERE [IsActive] = 1;
            """;
        var taxRates = (await connection.QueryAsync<TaxRateCandidate>(new CommandDefinition(taxSql, cancellationToken: cancellationToken))).ToDictionary(x => x.Id);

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
