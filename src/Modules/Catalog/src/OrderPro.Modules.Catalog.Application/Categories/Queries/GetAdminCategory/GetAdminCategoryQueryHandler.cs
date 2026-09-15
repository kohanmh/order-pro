using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategories;
using OrderPro.Modules.Catalog.Domain.Categories;

namespace OrderPro.Modules.Catalog.Application.Categories.Queries.GetAdminCategory;

internal sealed class GetAdminCategoryQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminCategoryQuery, CategoryAdminResponse>
{
    public async Task<Result<CategoryAdminResponse>> Handle(
        GetAdminCategoryQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                c.Id,
                c.Name,
                c.Slug,
                c.ParentId,
                c.ImagePath,
                c.SortOrder,
                c.TaxRateId,
                c.IsActive,
                c.CreatedAtUtc,
                c.RowVersion
            FROM [catalog].Categories AS c
            WHERE c.Id = @Id;

            SELECT CategoryId, Kind, MethodId
            FROM [catalog].CategoryMethodRestrictions
            WHERE CategoryId = @Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(sql, new { request.Id });
        CategoryRow? row = await grid.ReadSingleOrDefaultAsync<CategoryRow>();
        List<RestrictionRow> restrictions = (await grid.ReadAsync<RestrictionRow>()).AsList();
        if (row is null)
        {
            return Result.Failure<CategoryAdminResponse>(CategoryErrors.NotFound(request.Id));
        }

        return new CategoryAdminResponse(
            row.Id,
            row.Name,
            row.Slug,
            row.ParentId,
            row.ImagePath,
            row.SortOrder,
            row.TaxRateId,
            row.IsActive,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion),
            Methods(restrictions, nameof(CatalogMethodKind.Payment)),
            Methods(restrictions, nameof(CatalogMethodKind.Delivery)));
    }

    private static Guid[] Methods(IReadOnlyList<RestrictionRow> restrictions, string kind) =>
        [.. restrictions.Where(x => x.Kind == kind).Select(x => x.MethodId)];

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
