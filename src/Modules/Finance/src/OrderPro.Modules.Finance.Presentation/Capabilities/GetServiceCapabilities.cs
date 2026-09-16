using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Capabilities.Queries.GetServiceCapabilities;

namespace OrderPro.Modules.Finance.Presentation.Capabilities;

internal sealed class GetServiceCapabilities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/capabilities", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<ServiceCapabilityResponse> result =
                await sender.Send(new GetServiceCapabilitiesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<ServiceCapabilityResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Finance);
    }
}
