using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.LogoutUser;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class LogoutUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/logout", async (Request request, HttpRequest httpRequest, ISender sender) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            var command = new LogoutUserCommand(clientId, request.RefreshToken, BearerToken(httpRequest));
            Result result = await sender.Send(command);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    private static string? BearerToken(HttpRequest httpRequest)
    {
        string? authorization = httpRequest.Headers.Authorization.FirstOrDefault();
        const string prefix = "Bearer ";
        return !string.IsNullOrWhiteSpace(authorization)
            && authorization.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? authorization[prefix.Length..].Trim()
            : null;
    }

    internal sealed record Request(string RefreshToken);
}
