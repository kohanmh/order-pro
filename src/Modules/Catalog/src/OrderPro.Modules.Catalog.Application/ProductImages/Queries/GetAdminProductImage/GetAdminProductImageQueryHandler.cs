using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImages;
using OrderPro.Modules.Catalog.Application.ProductImages.Queries.Shared;

namespace OrderPro.Modules.Catalog.Application.ProductImages.Queries.GetAdminProductImage;

internal sealed class GetAdminProductImageQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IStorageProvider storage)
    : IQueryHandler<GetAdminProductImageQuery, ProductImageAdminResponse>
{
    public async Task<Result<ProductImageAdminResponse>> Handle(
        GetAdminProductImageQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                i.Id,
                i.ProductId,
                i.ImagePath,
                i.AltText,
                i.IsPrimary,
                i.SortOrder,
                i.RowVersion,
                p.Name AS ProductName,
                p.Sku AS ProductSku
            FROM [catalog].ProductImages AS i
            INNER JOIN [catalog].Products AS p ON p.Id = i.ProductId
            WHERE i.Id = @Id AND i.IsArchived = 0;
            """;

        ProductImageAdminRow? row =
            await connection.QuerySingleOrDefaultAsync<ProductImageAdminRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));

        if (row is null)
        {
            return Result.Failure<ProductImageAdminResponse>(ProductImageErrors.NotFound(request.Id));
        }

        return ProductImageAdminMapping.Map(row, storage);
    }
}
