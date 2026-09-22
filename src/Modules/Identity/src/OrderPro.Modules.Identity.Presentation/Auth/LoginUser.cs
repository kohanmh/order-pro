using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Presentation.Auth;

internal sealed class LoginUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/login", async (Request request, HttpRequest httpRequest, ISender sender) =>
        {
            string? clientId = httpRequest.Headers["clientId"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(clientId) || clientId != "admin" && clientId != "customer")
            {
                return Results.BadRequest(new
                {
                    Code = "Identity.InvalidClientId",
                    Message = "clientId is required or is invalid."
                });
            }
            var command = new LoginUserCommand(clientId, request.Username, request.Password);
            Result<UserLoginResponse> result = await sender.Send(command);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed class Request
    {
        public string Username { get; init; }
        public string Password { get; init; }
    }
}
