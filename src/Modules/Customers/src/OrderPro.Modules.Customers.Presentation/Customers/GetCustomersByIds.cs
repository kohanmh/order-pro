using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomersByIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/by-ids", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CustomerNameResponse>> result =
                await sender.Send(new GetCustomersByIdsQuery(request.Ids ?? []), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? Ids { get; init; }
    }
}
