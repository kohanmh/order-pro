using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class GetNotificationContacts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("identity/internal/notification-contacts", async (
            Request request,
            HttpContext httpContext,
            IOptions<IdentityInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<NotificationContactResponse>> result = await sender.Send(
                new GetNotificationContactsQuery(request.UserIds ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? UserIds { get; init; }
    }
}
