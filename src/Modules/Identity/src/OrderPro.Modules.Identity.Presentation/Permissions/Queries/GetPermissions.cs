using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Permissions.Queries.List;
using OrderPro.Modules.Identity.Presentation.Permissions;

namespace OrderPro.Modules.Identity.Presentation.Permissions.Queries;

internal sealed class GetPermissions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPermissionApi().MapGet("", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetPermissionsQuery(page, pageSize, searchTerm);

            Result<PaginatedResult<PermissionItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<PermissionItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
