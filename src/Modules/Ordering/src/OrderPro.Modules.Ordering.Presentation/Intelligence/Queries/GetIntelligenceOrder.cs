using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Presentation.Intelligence;

internal sealed class GetIntelligenceOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/intelligence/orders/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IntelligenceOrderResponse> result =
                await sender.Send(new GetIntelligenceOrderQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IntelligenceOrderResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
