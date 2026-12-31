using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class GetAdminPushSubscriptions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("push-subscriptions", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<PushSubscriptionAdminItemResponse>> result = await sender.Send(
                new GetAdminPushSubscriptionsQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<PushSubscriptionAdminItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
