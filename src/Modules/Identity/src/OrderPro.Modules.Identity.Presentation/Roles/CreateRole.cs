using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class CreateRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapPost("", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateRoleCommand(request.Name, request.PermissionIds ?? []);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/roles/{id}", new { id }), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        string Name,
        List<int>? PermissionIds);
}