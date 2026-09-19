using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Queries.All;
using OrderPro.Modules.Identity.Application.Roles.Queries.List;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class GetAllRoles : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("roles/all", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<List<AllRoleItemResponse>> result =
                await sender.Send(new GetAllRolesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<List<RoleItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Roles);
    }
}
