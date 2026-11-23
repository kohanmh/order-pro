using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;
using OrderPro.Modules.Identity.Application.Users.Commands.RefreshToken;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class RefreshToken : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/refresh-token", async (Request request, HttpRequest httpRequest, ISender sender) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            var command = new RefreshTokenCommand(clientId, request.RefreshToken);
            Result<UserLoginResponse> result = await sender.Send(command);

            return result.Match(
                Results.Ok,
                failure => ApiResults.Problem(
                    Result.Failure(Error.Unauthorized(failure.Error.Code, failure.Error.Description))));
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces<UserLoginResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);
    }

    internal sealed record Request(string RefreshToken);
}
