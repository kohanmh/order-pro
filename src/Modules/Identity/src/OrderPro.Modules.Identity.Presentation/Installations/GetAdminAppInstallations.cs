using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Installations.Queries.GetAdminAppInstallations;

namespace OrderPro.Modules.Identity.Presentation.Installations;

internal sealed class GetAdminAppInstallations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("app-installations", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AppInstallationAdminItemResponse>> result = await sender.Send(
                new GetAdminAppInstallationsQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<AppInstallationAdminItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
