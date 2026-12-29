using System.Security.Claims;
using System.Text.Json;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class ConfirmAssistantCheckout : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("assistant/checkout/{cartId:guid}/confirm", (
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
