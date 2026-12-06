using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Search;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;

internal sealed class GetAdminCategoriesQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminCategoriesQuery, PaginatedResult<CategoryAdminResponse>>
{
    public async Task<Result<PaginatedResult<CategoryAdminResponse>>> Handle(
        GetAdminCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        string normalized = PersianSearchNormalizer.NormalizeCollapsed(term);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                c.[Id]           AS {nameof(CategoryRow.Id)},
                c.[Name]         AS {nameof(CategoryRow.Name)},
                c.[Slug]         AS {nameof(CategoryRow.Slug)},
                c.[ParentId]     AS {nameof(CategoryRow.ParentId)},
                c.[ImagePath]    AS {nameof(CategoryRow.ImagePath)},
                c.[SortOrder]    AS {nameof(CategoryRow.SortOrder)},
                c.[TaxRateId]    AS {nameof(CategoryRow.TaxRateId)},
                c.[IsActive]     AS {nameof(CategoryRow.IsActive)},
                c.[CreatedAtUtc] AS {nameof(CategoryRow.CreatedAtUtc)},
                c.[RowVersion]   AS {nameof(CategoryRow.RowVersion)}
            FROM [catalog].[Categories] AS c
            ORDER BY c.[SortOrder] ASC, c.[Name] ASC;
            """;

        List<CategoryRow> rows = (await connection.QueryAsync<CategoryRow>(
            new CommandDefinition(sql, cancellationToken: cancellationToken))).AsList();

        List<RestrictionRow> restrictions = [];
        if (rows.Count > 0)
        {
            const string restrictionSql =
                """
                SELECT CategoryId, Kind, MethodId
                FROM [catalog].CategoryMethodRestrictions
                WHERE CategoryId IN @Ids
                """;

            restrictions = (await connection.QueryAsync<RestrictionRow>(new CommandDefinition(
                restrictionSql,
                new { Ids = rows.Select(x => x.Id).ToArray() }, cancellationToken: cancellationToken))).AsList();
        }

        HashSet<Guid> ids = [.. rows.Select(x => x.Id)];
        ILookup<Guid?, CategoryRow> byParent = rows.ToLookup<CategoryRow, Guid?>(x =>
            x.ParentId is Guid parentId && ids.Contains(parentId) ? parentId : null);

        HashSet<Guid> visiting = [];
        List<CategoryAdminResponse> forest = [];
        foreach (CategoryRow root in byParent[null])
        {
            forest.Add(Build(root));
        }

        if (!string.IsNullOrEmpty(term) || !string.IsNullOrEmpty(normalized))
        {
            forest = [.. forest.Select(node => Filter(node, term, normalized)).OfType<CategoryAdminResponse>()];
        }

        int totalCount = forest.Count;
        List<CategoryAdminResponse> pageItems = [.. forest
            .Skip((page - 1) * pageSize)
            .Take(pageSize)];

        return new PaginatedResult<CategoryAdminResponse>(pageItems, page, pageSize, totalCount);

        CategoryAdminResponse Build(CategoryRow row)
        {
            IReadOnlyList<CategoryAdminResponse> children = [];
            if (visiting.Add(row.Id))
            {
                children =
                [
                    .. byParent[row.Id].Select(Build)
                ];
                visiting.Remove(row.Id);
            }

            return ToResponse(row, restrictions, children, storage);
        }
    }

    private static CategoryAdminResponse? Filter(CategoryAdminResponse node, string term, string normalized)
    {
        bool selfMatch = Matches(node.Name, node.Slug, term, normalized);
        if (selfMatch)
        {
            return node;
        }

        CategoryAdminResponse[] kept =
        [
            .. (node.Children ?? []).Select(child => Filter(child, term, normalized)).OfType<CategoryAdminResponse>()
        ];

        return kept.Length == 0 ? null : node with { Children = kept };
    }

    private static bool Matches(string name, string slug, string term, string normalized)
    {
        if (!string.IsNullOrEmpty(term)
            && (name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || slug.Contains(term, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (string.IsNullOrEmpty(normalized))
        {
            return false;
        }

        return PersianSearchNormalizer.NormalizeCollapsed(name).Contains(normalized, StringComparison.Ordinal);
    }

    private static CategoryAdminResponse ToResponse(
        CategoryRow row,
        IReadOnlyList<RestrictionRow> restrictions,
        IReadOnlyList<CategoryAdminResponse> children,
        IStorageProvider storage) =>
        new(
            row.Id,
            row.Name,
            row.Slug,
            row.ParentId,
            storage.ToPublicPath(row.ImagePath),
            row.SortOrder,
            row.TaxRateId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            Methods(restrictions, row.Id, nameof(CatalogMethodKind.Payment)),
            Methods(restrictions, row.Id, nameof(CatalogMethodKind.Delivery)),
            children);

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, Guid categoryId, string kind) =>
        [.. restrictions.Where(x => x.CategoryId == categoryId && x.Kind == kind).Select(x => x.MethodId)];

    private sealed record CategoryRow(
        Guid Id,
        string Name,
        string Slug,
        Guid? ParentId,
        string ImagePath,
        int SortOrder,
        Guid? TaxRateId,
        bool IsActive,
        DateTime CreatedAtUtc,
        byte[] RowVersion);

    private sealed record RestrictionRow(Guid CategoryId, string Kind, Guid MethodId);
}
