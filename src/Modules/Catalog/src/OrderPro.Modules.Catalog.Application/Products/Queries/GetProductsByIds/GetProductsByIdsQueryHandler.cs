using System.Data.Common;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsByIds;

internal sealed class GetProductsByIdsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetProductsByIdsQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetProductsByIdsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> requested = request.ProductIds ?? [];
        if (requested.Count > 500 || requested.Any(x => x == Guid.Empty))
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(ProductErrors.InvalidProductIds);
        }

        Guid[] ids = IdentifierNormalizer.DistinctPreserve(requested);
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows);
        var map = composed.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey).Select(x => map[x]).ToArray();
    }
}
