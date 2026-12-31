using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Commands.RecordDiscountAttribution;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class RecordDiscountAttribution : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/discount-attributions", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DiscountAttributionResponse> result = await sender.Send(
                new RecordDiscountAttributionCommand(
                    request.DiscountUsageId,
                    request.Lines ?? [],
                    request.IdempotencyKey,
                    AccessToken.From(httpContext)),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public Guid DiscountUsageId { get; init; }
        public IReadOnlyList<DiscountAllocationLineInput>? Lines { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
