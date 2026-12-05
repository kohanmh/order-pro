using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.ExportAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProductSelection;

internal sealed class GetAdminProductSelectionQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminProductSelectionQuery, IReadOnlyList<ProductSelectionResponse>>
{
    public async Task<Result<IReadOnlyList<ProductSelectionResponse>>> Handle(
        GetAdminProductSelectionQuery request,
        CancellationToken cancellationToken)
    {
        if (!ExportAdminProductsQueryHandler.TryUnit(request.Unit, out string? unit))
        {
            return Result.Failure<IReadOnlyList<ProductSelectionResponse>>(ProductErrors.InvalidUnit);
        }

        var export = new ExportAdminProductsQuery(
            request.SearchTerm,
            request.HasImage,
            request.CategoryId,
            request.BrandId,
            request.TaxRateId,
            request.IsActive,
            request.Unit,
            request.CategoryIds);
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        Guid[] categoryIds = await AdminProductListSql.WithDescendantsAsync(
            connection,
            AdminProductListSql.ParseCategoryIds(request.CategoryIds),
            cancellationToken);
        const string whereSql = AdminProductListSql.Where;
        string sql =
            $"""
            SELECT p.[Id], p.[RowVersion]
            FROM [catalog].Products AS p
            {whereSql}
            ORDER BY p.Name ASC;
            """;

        List<SelectionRow> rows = (await connection.QueryAsync<SelectionRow>(
            new CommandDefinition(
                sql,
                ExportAdminProductsQueryHandler.Bind(export, term, unit, categoryIds),
                cancellationToken: cancellationToken))).AsList();

        return rows
            .Select(row => new ProductSelectionResponse(row.Id, Convert.ToBase64String(row.RowVersion ?? [])))
            .ToArray();
    }

    private sealed record SelectionRow(Guid Id, byte[]? RowVersion);
}
