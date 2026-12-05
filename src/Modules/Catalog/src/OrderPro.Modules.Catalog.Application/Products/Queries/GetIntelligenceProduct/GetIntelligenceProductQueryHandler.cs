using OrderPro.Modules.Catalog.Domain.Products;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProduct;

internal sealed class GetIntelligenceProductQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceProductQuery, IntelligenceProductResponse>
{
    public async Task<Result<IntelligenceProductResponse>> Handle(
        GetIntelligenceProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        ProductAdminRow? row = await connection.QuerySingleOrDefaultAsync<ProductAdminRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<IntelligenceProductResponse>(ProductErrors.NotFound(request.Id));
        }

        List<IntelligenceProductResponse> mapped =
            await IntelligenceProductMapper.MapAsync(connection, [row], cancellationToken);
        return mapped[0];
    }
}
