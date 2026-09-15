using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Identity.Application.Roles.Commands.CreateRole;

namespace OrderPro.Modules.Identity.Presentation.Roles;

internal sealed class CreateRole : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("roles", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateRoleCommand(request.Name, request.PermissionIds ?? []);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/roles/{id}", new { id }), ApiResults.Problem);
        })
        .AllowAnonymous()
        .WithTags(Tags.Roles);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public List<int>? PermissionIds { get; init; }
    }
}