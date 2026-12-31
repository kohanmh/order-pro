using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevice;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class GetAdminDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("devices/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeviceAdminResponse> result =
                await sender.Send(new GetAdminDeviceQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<DeviceAdminResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
