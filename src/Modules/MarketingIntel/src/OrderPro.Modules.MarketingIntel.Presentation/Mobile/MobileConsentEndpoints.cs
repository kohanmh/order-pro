using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Mobile;

internal sealed class MobileConsentEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/portal/consents", async (
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<MobileConsentResponse>> result =
                await sender.Send(new ListMobileConsentsQuery(claims.GetUserId()), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);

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
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class ConsentBody
    {
        public string Purpose { get; init; } = string.Empty;
        public string Channel { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public Guid? CustomerId { get; init; }
    }
}
