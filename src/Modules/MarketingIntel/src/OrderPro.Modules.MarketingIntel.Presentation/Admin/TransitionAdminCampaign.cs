using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class TransitionAdminCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/automation/campaigns/{id:guid}/transition", async (
            Guid id,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string action = (body.Action ?? string.Empty).Trim().ToLowerInvariant();
            HashSet<string> granted = claims.GetPermissions();
            string required = action == "approve" ? Permissions.ApproveCampaigns : Permissions.ManageCampaigns;
            if (!granted.Contains(required))
            {
                return Results.Forbid();
            }

            Result result = action switch
            {
                "submit" => await sender.Send(new SubmitIntelCampaignCommand(id), cancellationToken),
                "approve" => await sender.Send(new ApproveIntelCampaignCommand(id, claims.GetUserId()), cancellationToken),
                "start" => await sender.Send(new LaunchIntelCampaignCommand(id), cancellationToken),
                "stop" or "kill" => await sender.Send(new StopIntelCampaignCommand(id), cancellationToken),
                _ => Result.Failure(MarketingIntelErrors.InvalidTransition)
            };
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string? Action { get; init; }
    }
}
