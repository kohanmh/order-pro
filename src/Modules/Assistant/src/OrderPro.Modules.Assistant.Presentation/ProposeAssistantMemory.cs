using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using OrderPro.Modules.Assistant.Domain;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class ProposeAssistantMemory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("assistant/memory", async (
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new ProposeMemoryCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    body.Category,
                    body.Content),
                cancellationToken);
            return result.Match(
                id => Results.Ok(new { id, status = MemoryStatus.Proposed.ToString() }),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Category { get; init; } = "PreferredBrand";
        public string Content { get; init; } = string.Empty;
    }
}
