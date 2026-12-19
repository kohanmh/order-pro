using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetServiceCapabilities;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetServiceCapabilities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/capabilities", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<ServiceCapabilityResponse> result =
                await sender.Send(new GetServiceCapabilitiesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
