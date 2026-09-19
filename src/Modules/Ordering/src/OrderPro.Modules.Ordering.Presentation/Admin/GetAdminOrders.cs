using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrders;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/orders", async (
            string? status,
            Guid? customerId,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AdminOrderListItemResponse>> result =
                await sender.Send(new GetAdminOrdersQuery(status, customerId, limit), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<AdminOrderListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
