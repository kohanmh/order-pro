using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Identity.Application.Session.Queries.GetIdentitySession;

namespace OrderPro.Modules.Identity.Presentation.Session;

internal sealed class GetIdentitySession : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/session", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetIdentitySessionQuery(
                claims.GetUserId(),
                claims.GetPermissions().ToArray(),
                claims.GetExternalSessionId());

            Result<IdentitySessionResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IdentitySessionResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }
}
