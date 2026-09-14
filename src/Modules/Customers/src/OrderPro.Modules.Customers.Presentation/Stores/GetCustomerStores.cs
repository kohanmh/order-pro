using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetCustomerStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/stores", async (
            Guid customerId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreItemResponse>> result =
                await sender.Send(new GetCustomerStoresQuery(customerId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }
}
