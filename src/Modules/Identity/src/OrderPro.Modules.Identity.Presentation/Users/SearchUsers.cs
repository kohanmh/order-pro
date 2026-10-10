using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUsers;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class SearchUsers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchUsersResponse> result = await sender.Send(
                new SearchUsersQuery(
                    request.Q ?? "",
                    request.All,
                    request.Limit ?? 20,
                    request.Cursor,
                    request.Role),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<SearchUsersResponse>>(StatusCodes.Status200OK, "application/json");
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null,
        string? Role = null);
}
