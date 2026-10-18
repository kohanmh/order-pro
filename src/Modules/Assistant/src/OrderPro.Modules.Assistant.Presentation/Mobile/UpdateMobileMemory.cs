using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class UpdateMobileMemory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("mobile/assistant/memories/{id:guid}", async (
            Guid id,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateMemoryCommand(
                    id,
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    body.Content),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Content { get; init; } = string.Empty;
    }
}
