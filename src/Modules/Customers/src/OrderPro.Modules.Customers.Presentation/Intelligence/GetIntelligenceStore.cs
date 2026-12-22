using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;

namespace OrderPro.Modules.Customers.Presentation.Intelligence;

internal sealed class GetIntelligenceStore : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/stores/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IntelligenceStoreResponse> result =
                await sender.Send(new GetIntelligenceStoreQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
