using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

namespace OrderPro.Modules.Customers.Presentation.Intelligence;

internal sealed class GetIntelligenceCustomer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/customers/{id:guid}", async (
            Guid id,
            ClaimsPrincipal principal,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(principal, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IntelligenceCustomerResponse> result =
                await sender.Send(new GetIntelligenceCustomerQuery(id) { CallerId = userId }, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
