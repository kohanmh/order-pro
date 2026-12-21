using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/orders", async (
            int? page,
            int? pageSize,
            string? status,
            Guid? customerId,
            string? search,
            string? searchTerm,
            string? paymentMethodId,
            string? deliveryMethodId,
            DateTime? fromUtc,
            DateTime? toUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string? resolvedSearch = string.IsNullOrWhiteSpace(searchTerm) ? search : searchTerm;
            Result<PaginatedResult<AdminOrderListItemResponse>> result =
                await sender.Send(
                    new GetAdminOrdersQuery(
                        page ?? 1,
                        pageSize ?? 25,
                        status,
                        customerId,
                        resolvedSearch,
                        paymentMethodId,
                        deliveryMethodId,
                        fromUtc,
                        toUtc),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<PaginatedResult<AdminOrderListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
