using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListOperationalRecords : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/records/{kind}", async (
            string kind,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            return kind switch
            {
                "journey-runs" => (await sender.Send(new ListJourneyRunsQuery(), cancellationToken))
                    .Match(Results.Ok, ApiResults.Problem),
                "feature-snapshots" => (await sender.Send(new GetFeatureSnapshotsQuery(), cancellationToken))
                    .Match(Results.Ok, ApiResults.Problem),
                "scores" => (await sender.Send(new GetScoresQuery(1, 10), cancellationToken))
                    .Match(Results.Ok, ApiResults.Problem),
                "audits" => (await sender.Send(new ListAuditQuery(50), cancellationToken))
                    .Match(Results.Ok, ApiResults.Problem),
                _ => (await sender.Send(new ListOperationalRecordsQuery(kind), cancellationToken))
                    .Match(Results.Ok, ApiResults.Problem)
            };
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
