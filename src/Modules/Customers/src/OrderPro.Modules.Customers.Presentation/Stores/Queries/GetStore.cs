using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;

using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("{id:guid}", async (
            Guid id,
            ISender sender,
            ICacheService cacheService,
            CancellationToken cancellationToken) =>
        {
            string cacheKey = $"store:v2:{id}";
            StoreResponse? cached = await cacheService.GetAsync<StoreResponse>(cacheKey, cancellationToken);
            if (cached is not null)
            {
                return Results.Ok(cached);
            }

            Result<StoreResponse> result = await sender.Send(new GetStoreQuery(id), cancellationToken);

            if (result.IsSuccess)
            {
                await cacheService.SetAsync(cacheKey, result.Value, null, cancellationToken);
            }

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read);
    }
}
