using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

internal sealed class LookupProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<LookupProductsQuery, IReadOnlyList<ProductLookupResponse>>
{
    public async Task<Result<IReadOnlyList<ProductLookupResponse>>> Handle(
        LookupProductsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ProductIds is null || request.ProductIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<ProductLookupResponse>>(
                Array.Empty<ProductLookupResponse>());
        }

        Guid[] distinctIds = request.ProductIds.Distinct().ToArray();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                p.[Id]        AS Id,
                p.[Name]      AS Name,
                p.[Sku]       AS Sku,
                p.[Barcode]   AS Barcode,
                p.[BasePrice] AS BasePrice,
                p.[Unit]      AS Unit,
                p.[VendorId]  AS VendorId,
                COALESCE(v.[Name], N'') AS VendorName,
                p.[IsActive]  AS IsActive
            FROM [catalog].[Products] AS p
            LEFT JOIN [pricing].Vendors AS v ON v.[Id] = p.[VendorId]
            WHERE p.[Id] IN @Ids;
            """;

        List<ProductLookupRow> rows = (await connection.QueryAsync<ProductLookupRow>(
            new CommandDefinition(
                sql,
                new { Ids = distinctIds },
                cancellationToken: cancellationToken)))
            .AsList();

        ProductLookupResponse[] items =
        [
            .. rows.Select(row =>
            {
                string unit = row.Unit ?? string.Empty;
                return new ProductLookupResponse(
                    row.Id,
                    row.Name,
                    row.Sku,
                    row.Barcode,
                    row.BasePrice,
                    unit,
                    ProductUnitDisplay.ToFa(unit),
                    row.VendorId,
                    row.VendorName ?? string.Empty,
                    row.IsActive);
            })
        ];

        return Result.Success<IReadOnlyList<ProductLookupResponse>>(items);
    }

    private sealed record ProductLookupRow(
        Guid Id,
        string Name,
        string Sku,
        string Barcode,
        decimal BasePrice,
        string? Unit,
        Guid? VendorId,
        string? VendorName,
        bool IsActive);
}