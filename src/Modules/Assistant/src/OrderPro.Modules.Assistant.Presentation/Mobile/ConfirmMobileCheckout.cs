using System.Security.Claims;
using System.Text.Json;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class ConfirmMobileCheckout : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/assistant/checkout/{cartId:guid}/confirm", (
            Guid cartId,
            JsonElement body,
            HttpContext httpContext,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
            AssistantHttp.Checkout(cartId, body, httpContext, claims, sender, confirm: true, cancellationToken))
        .RequireAuthorization(Permissions.CustomerAssistantWrite, Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
