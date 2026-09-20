using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Permissions.Queries.ListPermissionsGrouped;
using OrderPro.Modules.Identity.Presentation.Roles;

namespace OrderPro.Modules.Identity.Presentation.Permissions.Queries;

internal sealed class GetPermissionsGroupedQuerys : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPermissionApi().MapGet("GetPermissionsGrouped", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {

            Result<List<PermissionModuleResponse>> result =
                await sender.Send(new GetPermissionsGroupedQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<List<PermissionModuleResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
