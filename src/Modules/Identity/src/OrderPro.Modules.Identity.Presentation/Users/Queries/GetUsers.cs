
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUsers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapGet("", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetUsersQuery(Page: page, PageSize: pageSize, searchTerm ?? "");

            Result<PaginatedResult<UserItemResponse>> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<UserItemResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}