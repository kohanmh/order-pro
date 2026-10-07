using System.Text.Json.Serialization;
using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;
using OrderPro.Modules.Identity.Domain.Roles;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class CreateRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapRoleApi().MapPost("", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateRoleCommand(
                request.Name,
                request.Application,
                request.PermissionIds ?? []);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/roles/{id}", new { id }), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        string Name,
        [property: JsonConverter(typeof(JsonStringEnumConverter))]
        ApplicationType Application,
        List<int>? PermissionIds);
}