using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;

namespace OrderPro.Modules.MarketingIntel.Presentation.Mobile;

internal sealed class UpsertMobileConsent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("mobile/portal/consents", async (
            ConsentBody body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new UpsertMobileConsentCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.Purpose,
                    body.Channel,
                    body.Status),
                cancellationToken);

            return result.Match(
                id => Results.Ok(new { id }),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel)
        .WithName("UpsertMobileConsent")
        .Accepts<ConsentBody>("application/json")
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status401Unauthorized);
    }

    internal sealed class ConsentBody
    {
        public string Purpose { get; init; } = string.Empty;
        public string Channel { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public Guid? CustomerId { get; init; }
    }
}