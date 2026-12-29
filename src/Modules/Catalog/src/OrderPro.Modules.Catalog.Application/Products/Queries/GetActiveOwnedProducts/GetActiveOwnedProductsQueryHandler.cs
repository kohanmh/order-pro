using System.Text.Json;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetActiveOwnedProducts;

internal sealed class GetActiveOwnedProductsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetActiveOwnedProductsQuery, IReadOnlyList<OwnedProductResponse>>
{
    public async Task<Result<IReadOnlyList<OwnedProductResponse>>> Handle(
        GetActiveOwnedProductsQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] vendorIds =
        [
            .. (request.VendorIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (vendorIds.Length == 0)
        {
            return Array.Empty<OwnedProductResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                p.[Id],
                p.[VendorID] AS VendorId,
                p.[MinOrderQuantity],
                p.[MaxOrderQuantity],
                p.[PackSize],
                p.[IsActive]
            FROM [catalog].[Products] AS p
            INNER JOIN OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$') AS owner
                ON owner.Id = p.[VendorID]
            WHERE p.[IsActive] = 1
              AND p.[VendorID] IS NOT NULL
              AND p.[VendorID] <> @EmptyId;
            """;

        OwnedProductResponse[] rows =
        [
            .. await connection.QueryAsync<OwnedProductResponse>(
                new CommandDefinition(
                    sql,
                    new { VendorIds = JsonSerializer.Serialize(vendorIds), EmptyId = Guid.Empty },
                    cancellationToken: cancellationToken))
        ];
        return rows;
    }
}
