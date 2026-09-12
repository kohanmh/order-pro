using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Identity.Application.Users.Commands.LoginUser;

namespace OrderPro.Modules.Identity.Presentation.Accounts;

internal sealed class LoginUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/login", async (Request request, ISender sender) =>
        {
            var command = new LoginUserCommand(request.Username, request.Password);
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
