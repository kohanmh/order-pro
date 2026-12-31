using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetApplications;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetApplications : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapGet("applications", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ApplicationItemResponse>> result =
                await sender.Send(new GetApplicationsQuery(searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<IReadOnlyList<ApplicationItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
