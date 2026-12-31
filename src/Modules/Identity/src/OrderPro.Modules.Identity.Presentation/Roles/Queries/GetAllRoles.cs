using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.All;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetAllRoles : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapGet("all", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<List<AllRoleItemResponse>> result =
                await sender.Send(new GetAllRolesQuery(searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<List<RoleItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
