using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Domain.Search;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class AdminProductListSql
{
    /// <summary>
    /// Category filters use EXISTS, so a product in several selected categories
    /// is counted and listed once (same distinctness as the Python changelist).
    /// </summary>
    internal const string Where =
        """
        WHERE
            (
                @Search IS NULL
                OR @Search = ''
                OR p.Name LIKE '%' + @Search + '%'
                OR p.Slug LIKE '%' + @Search + '%'
                OR p.Sku LIKE '%' + @Search + '%'
                OR p.Barcode LIKE '%' + @Search + '%'
                OR p.SearchName LIKE '%' + @Search + '%'
                OR (@Normalized <> '' AND p.SearchName LIKE '%' + @Normalized + '%')
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].Brands AS brand
                    WHERE brand.Id = p.BrandId
                      AND brand.Name LIKE '%' + @Search + '%'
                )
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].TaxRates AS tax
                    WHERE tax.Id = p.TaxRateId
                      AND tax.Name LIKE '%' + @Search + '%'
                )
            )
            AND (
                @HasImage IS NULL
                OR (
                    @HasImage = 1
                    AND EXISTS (
                        SELECT 1
                        FROM [catalog].ProductImages AS i
                        WHERE i.ProductId = p.Id
                          AND i.IsPrimary = 1
                          AND i.IsArchived = 0
                    )
                )
                OR (
                    @HasImage = 0
                    AND NOT EXISTS (
                        SELECT 1
                        FROM [catalog].ProductImages AS i
                        WHERE i.ProductId = p.Id
                          AND i.IsPrimary = 1
                          AND i.IsArchived = 0
                    )
                )
            )
            AND (@Sku = '' OR CHARINDEX(@Sku, p.Sku) > 0)
            AND (@Barcode = '' OR CHARINDEX(@Barcode, p.Barcode) > 0)
            AND (
                @VendorId IS NULL
                OR p.VendorID = @VendorId
                OR p.Id IN (
                    SELECT offered.Id FROM OPENJSON(@VendorProductIds) WITH (Id uniqueidentifier '$') AS offered
                )
            )
            AND (
                @HasCategoryId = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                      AND pc.CategoryId IN @CategoryTreeIds
                )
            )
            AND (
                @HasCategoryIds = 0
                OR EXISTS (
                    SELECT 1
                    FROM [catalog].ProductCategories AS pc
                    WHERE pc.ProductId = p.Id
                      AND pc.CategoryId IN @CategoryIds
                )
            )
            AND (@BrandId IS NULL OR p.BrandId = @BrandId)
            AND (@TaxRateId IS NULL OR p.TaxRateId = @TaxRateId)
            AND (@IsActive IS NULL OR p.IsActive = @IsActive)
            AND (@Unit IS NULL OR p.Unit = @Unit)
        """;

    internal static Guid[] ParseCategoryIds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        var ids = new List<Guid>();
        foreach (string token in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(token, out Guid id) && id != Guid.Empty)
            {
                ids.Add(id);
            }
        }

        return [.. ids.Distinct()];
    }

    /// <summary>
    /// Selected categories plus every descendant, so a parent filter matches
    /// products assigned to a child category.
    /// </summary>
    internal static async Task<Guid[]> WithDescendantsAsync(
        DbConnection connection,
        Guid[] roots,
        CancellationToken cancellationToken)
    {
        if (roots.Length == 0)
        {
            return roots;
        }

        List<CategoryNode> nodes = (await connection.QueryAsync<CategoryNode>(
            new CommandDefinition(
                "SELECT [Id], [ParentId] FROM [catalog].Categories",
                cancellationToken: cancellationToken))).AsList();

        var childrenByParent = new Dictionary<Guid, List<Guid>>();
        foreach (CategoryNode node in nodes)
        {
            if (node.ParentId is not Guid parent || parent == Guid.Empty)
            {
                continue;
            }

            if (!childrenByParent.TryGetValue(parent, out List<Guid>? children))
            {
                children = [];
                childrenByParent[parent] = children;
            }

            children.Add(node.Id);
        }

        var expanded = new HashSet<Guid>(roots);
        var pending = new Queue<Guid>(roots);
        while (pending.Count > 0)
        {
            Guid current = pending.Dequeue();
            if (!childrenByParent.TryGetValue(current, out List<Guid>? children))
            {
                continue;
            }

            foreach (Guid child in children)
            {
                if (expanded.Add(child))
                {
                    pending.Enqueue(child);
                }
            }
        }

        return [.. expanded];
    }

    private sealed record CategoryNode(Guid Id, Guid? ParentId);

    /// <summary>
    /// Products the vendor actively offers in Pricing. The SQL adds the products
    /// it owns (<c>Products.VendorID</c>), which need no cross-module call.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> VendorProductIdsAsync(
        IPricingApi pricingApi,
        Guid? vendorId,
        CancellationToken cancellationToken) =>
        NullIfEmpty(vendorId) is Guid vendor
            ? await pricingApi.GetActiveProductIdsForVendorAsync(vendor, cancellationToken)
            : [];

    /// <summary>Binds every parameter of <see cref="Where"/>.</summary>
    internal static async Task<DynamicParameters> BindAsync(
        DbConnection connection,
        AdminProductListFilter filter,
        string? unit,
        IReadOnlyList<Guid> vendorProductIds,
        CancellationToken cancellationToken)
    {
        string term = Term(filter.SearchTerm);
        Guid[] categoryTreeIds = await WithDescendantsAsync(
            connection,
            NullIfEmpty(filter.CategoryId) is Guid category ? [category] : [],
            cancellationToken);
        Guid[] categoryIds = await WithDescendantsAsync(
            connection,
            ParseCategoryIds(filter.CategoryIds),
            cancellationToken);

        var parameters = new DynamicParameters();
        parameters.Add("Search", term);
        parameters.Add("Normalized", PersianSearchNormalizer.NormalizeCollapsed(term));
        parameters.Add("Sku", Term(filter.Sku));
        parameters.Add("Barcode", Term(filter.Barcode));
        parameters.Add("VendorId", NullIfEmpty(filter.VendorId));
        parameters.Add("VendorProductIds", JsonSerializer.Serialize(vendorProductIds));
        parameters.Add("HasImage", filter.HasImage);
        parameters.Add("HasCategoryId", categoryTreeIds.Length > 0 ? 1 : 0);
        parameters.Add("CategoryTreeIds", categoryTreeIds.Length > 0 ? categoryTreeIds : [Guid.Empty]);
        parameters.Add("HasCategoryIds", categoryIds.Length > 0 ? 1 : 0);
        parameters.Add("CategoryIds", categoryIds.Length > 0 ? categoryIds : [Guid.Empty]);
        parameters.Add("BrandId", NullIfEmpty(filter.BrandId));
        parameters.Add("TaxRateId", NullIfEmpty(filter.TaxRateId));
        parameters.Add("IsActive", filter.IsActive);
        parameters.Add("Unit", unit);
        return parameters;
    }

    private static string Term(string? raw) => PagingNormalizer.Normalize(1, 1, raw).Term;

    private static Guid? NullIfEmpty(Guid? id) => id is { } value && value != Guid.Empty ? value : null;
}
