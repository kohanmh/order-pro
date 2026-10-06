using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoresByCustomerIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapPost("by-customer-ids", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CustomerStoresResponse>> result =
                await sender.Send(new GetStoresByCustomerIdsQuery(request.CustomerIds ?? []), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? CustomerIds { get; init; }
    }
}
