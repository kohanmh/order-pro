using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliverySlots;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class GetDeliverySlots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/routing/slots", async (
            DateOnly? serviceDate,
            Guid? vendorBranchId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new GetDeliverySlotsQuery(serviceDate, vendorBranchId);

            Result<IReadOnlyList<DeliverySlotResponse>> result = await sender.Send(command, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<DeliverySlotResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }
}
