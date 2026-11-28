using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.UpdateUserStatus;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class UpdateUserStatus : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPatch("{id:guid}/status", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateUserStatusCommand(
                UserId: id,
                Status: request.Status);

            Result result = await sender.Send(command, cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.ModifyUser);
    }

    internal sealed class Request
    {
        public UserStatus Status { get; init; }
    }
}
