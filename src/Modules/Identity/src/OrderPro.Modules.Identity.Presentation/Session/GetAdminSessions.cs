using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Session.Queries.GetAdminSessions;

namespace OrderPro.Modules.Identity.Presentation.Session;

internal sealed class GetAdminSessions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("sessions", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<SessionAdminItemResponse>> result = await sender.Send(
                new GetAdminSessionsQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<SessionAdminItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
