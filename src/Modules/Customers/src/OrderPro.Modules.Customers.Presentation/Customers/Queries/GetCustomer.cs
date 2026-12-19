using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using MediatR;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CustomerResponse> result = await sender.Send(new GetCustomerQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
