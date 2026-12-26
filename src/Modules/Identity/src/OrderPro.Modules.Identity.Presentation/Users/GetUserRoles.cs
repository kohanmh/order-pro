using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserRoles;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUserRoles : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("{id:guid}/user-roles", async (
            Guid id,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<UserRoleResponse>> result =
                await sender.Send(new GetUserRolesQuery(id, searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<IReadOnlyList<UserRoleResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
