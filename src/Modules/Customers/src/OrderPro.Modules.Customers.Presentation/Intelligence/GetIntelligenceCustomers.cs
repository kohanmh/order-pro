using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

namespace OrderPro.Modules.Customers.Presentation.Intelligence;

internal sealed class GetIntelligenceCustomers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/customers", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<IntelligenceCustomerResponse>> result =
                await sender.Send(new GetIntelligenceCustomersQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
