using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.UpdateUser;
using OrderPro.Modules.Identity.Domain.Users;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class UpdateUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPut("{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateUserCommand(
                id,
                request.FirstName,
                request.LastName,
                request.Username,
                request.Email,
                request.Mobile,
                request.Position,
                request.EmailVerified,
                request.MobileVerified,
                request.Status,
                request.IsApprover,
                request.IsAdmin,
                request.IsSuperuser);

            Result result = await sender.Send(command, cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        string FirstName,
        string LastName,
        string? Username,
        string Email,
        string Mobile,
        string? Position,
        bool EmailVerified,
        bool MobileVerified,
        UserStatus Status,
        bool IsApprover,
        bool IsAdmin,
        bool IsSuperuser);
}
