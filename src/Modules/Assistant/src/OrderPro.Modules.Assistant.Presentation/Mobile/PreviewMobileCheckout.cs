using System.Security.Claims;
using System.Text.Json;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class PreviewMobileCheckout : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/assistant/checkout/{cartId:guid}/preview", (
            Guid cartId,
            JsonElement body,
            HttpContext httpContext,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
            AssistantHttp.Checkout(cartId, body, httpContext, claims, sender, confirm: false, cancellationToken))
        .RequireAuthorization(Permissions.CustomerAssistantWrite, Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
