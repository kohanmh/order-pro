using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProduct;

internal sealed class GetProductQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProductQuery, ProductCardResponse>
{
    public async Task<Result<ProductCardResponse>> Handle(
        GetProductQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, [request.Id]);
        if (rows.Count == 0)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.NotFound(request.Id));
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);
        return composed[0];
    }
}
