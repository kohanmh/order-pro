using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetDriverLiabilities;

namespace OrderPro.Modules.Ordering.Presentation.Returns;

internal sealed class GetReturnDriverLiabilities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/returns/driver-liabilities", async (
            Guid? driverId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DriverLiabilityResponse>> result =
                await sender.Send(new GetDriverLiabilitiesQuery(driverId, status), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<DriverLiabilityResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Returns);
    }
}
