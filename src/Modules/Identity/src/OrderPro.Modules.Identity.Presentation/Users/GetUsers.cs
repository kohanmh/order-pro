
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsers;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class GetUsers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("users", async (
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
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<PaginatedResult<UserItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Identity);
    }
}