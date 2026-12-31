using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Notification.Application.Deliveries.Queries.GetAdminDeliveries;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class GetAdminDeliveries : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("notification/admin/deliveries", async (
            int? page,
            int? pageSize,
            string? channel,
            string? status,
            string? correlationId,
            DateTime? fromUtc,
            DateTime? toUtc,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<DeliveryAdminResponse>> result = await sender.Send(
                new GetAdminDeliveriesQuery(page ?? 1, pageSize ?? 50, channel, status, correlationId, fromUtc, toUtc, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadDeliveries)
        .Produces<Result<PaginatedResult<DeliveryAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }
}
