using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Presentation.Intelligence;

internal sealed class GetIntelligenceOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/intelligence/orders", async (
            Guid? customerId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<IntelligenceOrderResponse>> result =
                await sender.Send(new GetIntelligenceOrdersQuery(customerId, searchTerm ?? string.Empty), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<IntelligenceOrderResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
