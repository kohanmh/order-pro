using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;

namespace OrderPro.Modules.MarketingIntel.Presentation.Mobile;

internal sealed class ListMobileConsents : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/consents", async (
            string? searchTerm,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<MobileConsentResponse>> result =
                await sender.Send(
                    new ListMobileConsentsQuery(claims.GetUserId(), searchTerm ?? string.Empty),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerConsentsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel)
        .WithName("ListMobileConsents")
        .Produces<IReadOnlyList<MobileConsentResponse>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);
    }
}