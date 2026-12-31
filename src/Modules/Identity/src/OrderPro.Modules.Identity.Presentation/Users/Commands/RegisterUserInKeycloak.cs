using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.RegisterIdentity;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class RegisterUserInKeycloak : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("register-user-in-keycloak", async (Request request, ISender sender) =>
        {
            var command = new RegisterIdentityCommand(request.UserId,
                request.FirstName, request.LastName,
                request.Email, request.Mobile,
                request.Password, request.ConfirmPassword);

            Result<Guid> result = await sender.Send(command);

            return result.Match(Results.Ok, ApiResults.Problem);
        }).AllowAnonymous();
    }
    
    internal sealed class Request
    {
        public Guid UserId { get; set; }
        public string FirstName { get; init; }
        public string LastName { get; init; }
        public string Mobile { get; init; }
        public string Email { get; init; }
        public string Password { get; init; }
        public string ConfirmPassword { get; init; }
    }
}
