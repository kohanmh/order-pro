using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminDriverLiabilities;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminDriverLiabilities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/driver-liabilities", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DriverLiabilityResponse>> result =
                await sender.Send(
                    new GetAdminDriverLiabilitiesQuery(searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<DriverLiabilityResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
