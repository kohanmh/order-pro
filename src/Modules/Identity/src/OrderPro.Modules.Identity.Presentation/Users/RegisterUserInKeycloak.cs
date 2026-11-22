using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class RegisterUserInKeycloak : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("register-user-in-keycloak", async (ISender sender) =>
        {
            return Results.Ok;
        });
    }
}
