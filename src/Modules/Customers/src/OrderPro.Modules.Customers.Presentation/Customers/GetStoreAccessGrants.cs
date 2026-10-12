using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetStoreAccessGrants : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("store-access-grants", async (
            Guid userId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<StoreAccessGrantsResponse> result =
                await sender.Send(new GetStoreAccessGrantsQuery(userId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Access)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
