using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class OpenMobileConversation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/assistant/conversations", async (
            Request body,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileConversationResponse> result = await sender.Send(
                new OpenMobileConversationCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    MobileAssistantHttp.Bearer(httpContext)),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }
}
