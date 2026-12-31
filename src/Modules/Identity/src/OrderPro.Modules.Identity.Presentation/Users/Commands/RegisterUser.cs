using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.RegisterUser;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class RegisterUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("", async (Request request, ISender sender) =>
        {
            var command = new RegisterUserCommand(request.FirstName, request.LastName, request.Email, request.Mobile, request.Password, request.ConfirmPassword);

            Result<Guid> result = await sender.Send(command);

            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public string FirstName { get; init; }
        public string LastName { get; init; }
        public string Mobile { get; init; }
        public string Email { get; init; }
        public string Password { get; init; }
        public string ConfirmPassword { get; init; }
    }
}
