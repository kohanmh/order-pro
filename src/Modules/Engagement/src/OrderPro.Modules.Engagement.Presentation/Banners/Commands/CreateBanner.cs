using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class CreateBanner : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/banners", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateBannerCommand(
                    request.Title,
                    request.MediaObjectKey,
                    request.TargetPath,
                    request.SortOrder,
                    request.StartsAtUtc,
                    request.EndsAtUtc,
                    request.IdempotencyKey,
                    request.CustomerIds,
                    request.CustomerCategoryIds),
                cancellationToken);

            return result.Match(id => Results.Created($"/engagement/admin/banners/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Banners);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string MediaObjectKey { get; init; } = string.Empty;
        public string TargetPath { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public DateTime? StartsAtUtc { get; init; }
        public DateTime? EndsAtUtc { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<Guid> CustomerIds { get; init; } = [];
        public IReadOnlyList<Guid> CustomerCategoryIds { get; init; } = [];
    }
}
