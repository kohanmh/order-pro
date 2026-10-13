using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue;

namespace OrderPro.Modules.Ordering.Presentation.Dashboard;

internal sealed class GetOrderActionQueue : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("dashboard/orders/action-queue", async (
            DateTime? fromUtc,
            DateTime? toUtc,
            int? attentionLimit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<OrderActionQueueResponse> result = await sender.Send(
                new GetOrderActionQueueQuery(fromUtc, toUtc, attentionLimit ?? 5),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<OrderActionQueueResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Dashboard);
    }
}
