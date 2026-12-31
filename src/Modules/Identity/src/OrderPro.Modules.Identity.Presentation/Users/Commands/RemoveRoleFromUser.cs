using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.RemoveRole;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class RemoveRoleFromUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapDelete("{userId:guid}/roles/{roleId:int}", async (
            Guid userId,
            int roleId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new RemoveRoleFromUserCommand(userId, roleId);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}