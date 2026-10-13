using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Queries.GetAdminDevices;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class GetAdminDevices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("devices", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<DeviceAdminItemResponse>> result = await sender.Send(
                new GetAdminDevicesQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<DeviceAdminItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
