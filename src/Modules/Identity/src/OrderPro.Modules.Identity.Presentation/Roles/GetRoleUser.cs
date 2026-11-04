using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetRoleUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapGet("{id:int}/users", async (
            int id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RoleUserResponse>> result =
                await sender.Send(new GetRoleUserQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<IReadOnlyList<RoleUserResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
