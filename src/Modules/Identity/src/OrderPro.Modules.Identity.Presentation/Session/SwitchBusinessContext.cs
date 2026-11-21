using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Session.Commands.SwitchBusinessContext;

namespace OrderPro.Modules.Identity.Presentation.Session;

internal sealed class SwitchBusinessContext : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/session/switch-business", async (
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new SwitchBusinessContextCommand(
                    claims.GetUserId(),
                    claims.GetExternalSessionId(),
                    body.CustomerId,
                    body.StoreId),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces(StatusCodes.Status204NoContent);
    }

    private sealed record Request(Guid CustomerId, Guid StoreId);
}
