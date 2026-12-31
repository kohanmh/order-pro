using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.GetRole;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapGet("{id:int}", async (
            int id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<RoleDetailResponse> result = await sender.Send(new GetRoleQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<RoleDetailResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
