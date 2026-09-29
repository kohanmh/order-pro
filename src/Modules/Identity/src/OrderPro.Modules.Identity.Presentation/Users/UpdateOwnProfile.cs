using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Users.Commands.UpdateOwnProfile;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Users;

internal sealed class UpdateOwnProfile : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("profile", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateOwnProfileCommand(claims.GetUserId(), request.Position),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity)
        .Produces(StatusCodes.Status204NoContent);
    }

    internal sealed record Request(string? Position);
}
