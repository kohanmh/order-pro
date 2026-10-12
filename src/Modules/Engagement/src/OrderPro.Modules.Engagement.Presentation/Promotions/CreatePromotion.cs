using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Commands.CreatePromotion;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class CreatePromotion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/promotions", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreatePromotionCommand(
                    request.Code,
                    request.ValueKind,
                    request.Value,
                    request.MinimumAmount,
                    request.UsageLimit,
                    request.Budget,
                    request.StartsAtUtc,
                    request.EndsAtUtc,
                    request.IsActive,
                    request.IdempotencyKey),
                cancellationToken);

            return result.Match(id => Results.Created($"/engagement/admin/promotions/{id}", new { id }), ApiResults.Problem);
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
    }
}
