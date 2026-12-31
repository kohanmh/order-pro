using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.ChangePassword;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class ChangePassword : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/change-password", async (
            Request request,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string? clientId = AuthClients.TryRead(httpRequest, out string parsedClientId) ? parsedClientId : null;
            Result result = await sender.Send(
                new ChangePasswordCommand(
                    claims.GetUserId(),
                    clientId,
                    request.CurrentPassword,
                    request.NewPassword,
                    request.NewConfirmPassword),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces(StatusCodes.Status204NoContent);
    }

    internal sealed class Request
    {
        public string CurrentPassword { get; init; } = string.Empty;
        public string NewPassword { get; init; } = string.Empty;
        public string NewConfirmPassword { get; init; } = string.Empty;
    }
}
