using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomerStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/stores", async (
            Guid customerId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CustomerStoreResponse>> result =
                await sender.Send(new GetCustomerStoresQuery(customerId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
