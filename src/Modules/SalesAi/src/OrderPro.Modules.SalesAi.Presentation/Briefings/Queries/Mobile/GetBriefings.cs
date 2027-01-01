using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class GetBriefings : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("sales-ai/briefings", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<BriefingItemResponse>> result = await sender.Send(
                new GetBriefingsQuery(
                    request.Page,
                    request.PageSize ?? 10,
                    claims.GetUserId(),
                    request.Day ?? DateOnly.FromDateTime(DateTime.UtcNow)),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .Produces<Result<PaginatedResult<BriefingItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
        public DateOnly? Day { get; init; }
    }
}
