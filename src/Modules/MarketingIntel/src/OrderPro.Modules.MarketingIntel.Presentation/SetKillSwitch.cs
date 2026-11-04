using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Commands.SetKillSwitch;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class SetKillSwitch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/kill-switch", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new SetKillSwitchCommand(body.Scope, body.Blocked), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageKillSwitch)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public KillScope Scope { get; init; }
        public bool Blocked { get; init; }
    }
}
