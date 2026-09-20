using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Users.Commands.AssignRoles;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class AssignRolesToUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapUserApi().MapPost("{userId:guid}/roles", async (Guid userId, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new AssignRolesToUserCommand(userId, request.RoleIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed record Request(List<int> RoleIds);
}