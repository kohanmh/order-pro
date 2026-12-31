using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;

namespace OrderPro.Modules.Engagement.Presentation.Banners;

internal sealed class UpdateBanner : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("engagement/admin/banners/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateBannerCommand(
                    id,
                    request.Title,
                    request.MediaObjectKey,
                    request.TargetPath,
                    request.SortOrder,
                    request.StartsAtUtc,
                    request.EndsAtUtc,
                    request.IsActive,
                    request.IdempotencyKey,
                    request.RowVersion ?? string.Empty,
                    request.CustomerIds,
                    request.CustomerCategoryIds),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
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
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? RowVersion { get; init; }
        public IReadOnlyList<Guid> CustomerIds { get; init; } = [];
        public IReadOnlyList<Guid> CustomerCategoryIds { get; init; } = [];
    }
}
