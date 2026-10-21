using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Update;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class UpdateAdminConsent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/consents/{id:guid}", async (
            Guid id,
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

            Result result = await sender.Send(
                new UpdateConsentCommand(
                    id,
                    body.UserId,
                    body.CustomerId,
                    body.Destination,
                    channel,
                    decision,
                    purpose,
                    body.Source,
                    body.Notes),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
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
