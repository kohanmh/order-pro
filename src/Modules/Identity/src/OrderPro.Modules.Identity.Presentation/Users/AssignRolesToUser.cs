using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Identity.Application.Users.Commands.AssignRoles;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class AssignRolesToUser : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("users/{userId:guid}/roles", async (Guid userId, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new AssignRolesToUserCommand(userId, request.RoleIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .AllowAnonymous()
        .WithTags(Tags.Identity);
    }

    internal sealed class Request
    {
        public List<int> RoleIds { get; init; } = [];
    }
}