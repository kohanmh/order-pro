using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Commands.UpdateRole;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class UpdateRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapPut("{id:int}", async (
            int id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateRoleCommand(id, request.Name, request.PermissionIds ?? []);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        string Name,
        List<int>? PermissionIds);
}
