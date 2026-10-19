using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class LoginUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/login", async (LoginRequest request, HttpRequest httpRequest, ISender sender) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }
            var command = new LoginUserCommand(clientId, request.Username, request.Password);
            Result<UserLoginResponse> result = await sender.Send(command);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed class LoginRequest
    {
        public string Username { get; init; }
        public string Password { get; init; }
    }
}
