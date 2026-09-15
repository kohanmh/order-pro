using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

internal sealed class GetAdminProductQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminProductQuery, ProductAdminResponse>
{
    public async Task<Result<ProductAdminResponse>> Handle(
        GetAdminProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT
                p.Id,
                p.Name,
                p.Slug,
                p.Sku,
                p.Barcode,
                p.BrandId,
                p.TaxRateId,
                p.Description,
                p.Unit,
                p.MinOrderQuantity,
                p.MaxOrderQuantity,
                p.PackSize,
                p.PiecesPerCarton,
                p.BasePrice,
                p.IsActive,
                p.IsFeatured,
                p.SortOrder,
                p.OutsourceId,
                p.CreatedAtUtc,
                p.UpdatedAtUtc,
                p.RowVersion
            FROM [catalog].Products AS p
            WHERE p.Id = @Id;
            """;

        ProductAdminRow? row = await connection.QuerySingleOrDefaultAsync<ProductAdminRow>(sql, new { request.Id });
        if (row is null)
        {
            return Result.Failure<ProductAdminResponse>(ProductErrors.NotFound(request.Id));
        }

        List<ProductAdminResponse> items = await ProductAdminComposer.ComposeAsync(connection, [row]);
        return items[0];
    }
}
