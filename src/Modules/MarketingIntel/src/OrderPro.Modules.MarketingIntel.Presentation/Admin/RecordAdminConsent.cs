using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Consents.Commands.RecordConsents;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class RecordAdminConsent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/consents", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!IntelAdmin.TryChannel(body.Channel, out IntelChannel channel)
                || !Enum.TryParse(body.Decision, ignoreCase: true, out ConsentDecision decision)
                || !Enum.TryParse(body.Purpose ?? "Marketing", ignoreCase: true, out ConsentPurpose purpose))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result<Guid> result = await sender.Send(
                new RecordConsentCommand(
                    body.UserId,
                    body.Destination,
                    channel,
                    decision,
                    purpose,
                    body.CustomerId,
                    body.Source,
                    body.Notes),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid? UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string? Destination { get; init; }
        public string? Channel { get; init; }
        public string? Decision { get; init; }
        public string? Purpose { get; init; }
        public string? Source { get; init; }
        public string? Notes { get; init; }
    }
}
