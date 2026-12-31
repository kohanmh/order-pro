using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.UpdatePromotion;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class UpdatePromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("engagement/admin/promotions/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdatePromotionCommand(
                    id,
                    request.Code,
                    request.ValueKind,
                    request.Value,
                    request.MinimumAmount,
                    request.UsageLimit,
                    request.Budget,
                    request.StartsAtUtc,
                    request.EndsAtUtc,
                    request.IsActive,
                    request.IdempotencyKey,
                    request.RowVersion ?? string.Empty),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public string Code { get; init; } = string.Empty;
        public string ValueKind { get; init; } = string.Empty;
        public decimal Value { get; init; }
        public decimal MinimumAmount { get; init; }
        public int UsageLimit { get; init; }
        public decimal Budget { get; init; }
        public DateTime StartsAtUtc { get; init; }
        public DateTime EndsAtUtc { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? RowVersion { get; init; }
    }
}
