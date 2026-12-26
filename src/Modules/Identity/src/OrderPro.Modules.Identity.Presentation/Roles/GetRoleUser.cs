using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRoleUsers;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetRoleUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapGet("{id:int}/users", async (
            int id,
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<RoleUserResponse>> result =
                await sender.Send(new GetRoleUserQuery(id, page, pageSize, searchTerm ?? string.Empty), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<RoleUserResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
