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
            string? clientId = httpRequest.Headers["clientId"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(clientId) || clientId != "admin" && clientId != "customer")
            {
                return Results.BadRequest(new
                {
                    Code = "Identity.InvalidClientId",
                    Message = "clientId is required or is invalid."
                });
            }
            var command = new RefreshTokenCommand(clientId, request.RefreshToken);

            Result<UserLoginResponse> result = await sender.Send(command);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    internal sealed record Request(string RefreshToken);
}
