using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Commands.SetKillSwitch;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class SetAdminKillSwitch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/kill-switch", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!IntelAdmin.TryScope(body.Channel, out KillScope scope))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result result = await sender.Send(new SetKillSwitchCommand(scope, body.Killed), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageKillSwitch)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string? Channel { get; init; }
        public bool Killed { get; init; }
    }
}
