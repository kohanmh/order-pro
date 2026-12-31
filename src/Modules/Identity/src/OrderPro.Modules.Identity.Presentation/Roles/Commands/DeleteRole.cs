using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Commands.DeleteRole;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class DeleteRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapDelete("{id:int}", async (
            int id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new DeleteRoleCommand(id), cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}
