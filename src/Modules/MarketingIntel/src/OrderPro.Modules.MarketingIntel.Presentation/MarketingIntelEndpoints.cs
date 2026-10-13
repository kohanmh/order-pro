using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal static class InternalKey
{
    public static bool Matches(HttpContext httpContext, string configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        byte[] provided = Encoding.UTF8.GetBytes(httpContext.Request.Headers["X-Internal-Key"].ToString());
        byte[] expected = Encoding.UTF8.GetBytes(configured);
        return provided.Length == expected.Length && CryptographicOperations.FixedTimeEquals(provided, expected);
    }
}

internal sealed class MarketingIntelEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/events", async (TrackBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new TrackCustomerEventCommand(body.Name, body.CustomerId, body.UserId, body.PayloadJson, body.EventKey),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/events", async (int? take, string? eventType, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedEvent>> result = await sender.Send(new ListEventsQuery(take ?? 50, eventType), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/consents", async (ConsentBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new RecordConsentCommand(body.UserId, body.Destination, body.Channel, body.Decision, body.Purpose),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/consents", async (int? take, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedConsent>> result = await sender.Send(new ListConsentsQuery(take ?? 50), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/customer-360/{userId:guid}", async (Guid userId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Customer360> result = await sender.Send(new GetCustomer360Query(userId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/kill-switch", async (KillBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new SetKillSwitchCommand(body.Scope, body.Blocked), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageKillSwitch).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/kill-switch", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedKillSwitch>> result = await sender.Send(new ListKillSwitchesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/blacklist", async (BlacklistBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateBlacklistCommand(body.UserId, body.Destination, body.Reason), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/blacklist/{id:guid}/toggle", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ToggleBlacklistCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/blacklist", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedBlacklist>> result = await sender.Send(new ListBlacklistQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/segments", async (SegmentBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateSegmentCommand(body.Name, body.RuleJson), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.RunSegments).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/segments/{id:guid}/members", async (Guid id, MemberBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new AddSegmentMemberCommand(id, body.UserId), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/segments/{id:guid}/members", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(new ListSegmentMembersQuery(id), cancellationToken);
            return result.Match(ids => Results.Ok(new { userIds = ids }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/segments", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedSegment>> result = await sender.Send(new ListSegmentsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/campaigns", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedCampaign>> result = await sender.Send(new ListCampaignsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns", async (CampaignBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateIntelCampaignCommand(
                body.Title, body.Objective, body.Channel, body.SegmentId, body.ControlRate, body.VariantBRate,
                body.FrequencyCapCount, body.FrequencyCapHours, body.MessageTitle, body.MessageBody,
                body.VariantBTitle, body.VariantBBody, claims.GetUserId(),
                body.BudgetLimit, body.CostPerMessage, body.MinChurnScore, body.MinPropensityScore,
                body.RequireInStockProductId, body.Hypothesis, body.ScheduledAtUtc, body.KpiName,
                body.ConversionWindowDays < 1 ? 14 : body.ConversionWindowDays, body.ScenarioType), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/submit", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new SubmitIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/approve", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ApproveIntelCampaignCommand(id, claims.GetUserId()), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ApproveCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/launch", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new LaunchIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/stop", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new StopIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/journeys", async (NamedJsonBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateJourneyCommand(body.Name, body.Json), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/journeys", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedName>> result = await sender.Send(new ListJourneysQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/experiments", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedName>> result = await sender.Send(new ListExperimentsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/experiments", async (ExperimentBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateExperimentCommand(body.Name, body.Hypothesis), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/scores", async (ScoreBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new RecordCustomerScoreCommand(body.UserId, body.ScoreName, body.Value), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/internal/send-gate", async (
            GateBody body,
            HttpContext httpContext,
            IOptions<MarketingIntelOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<SendGate> result = await sender.Send(new EvaluateSendGateQuery(body.UserId, body.Destination, body.Channel), cancellationToken);
            return result.Match(gate => Results.Ok(new { allowed = gate.Allowed, reason = gate.Reason }), ApiResults.Problem);
        }).AllowAnonymous().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/segments/{id:guid}", async (Guid id, SegmentBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateSegmentCommand(id, body.Name, body.RuleJson), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.RunSegments).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/segments/preview", async (PreviewBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<SegmentPreview> result = await sender.Send(new PreviewSegmentCommand(body.SegmentId, body.RuleJson), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.RunSegments).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/segments/{id:guid}/materialize", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new MaterializeSegmentCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { added = count }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.RunSegments).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/segments/{id:guid}/export", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(new ListSegmentMembersQuery(id), cancellationToken);
            if (result.IsFailure)
            {
                return ApiResults.Problem(Result.Failure(result.Error));
            }

            string csv = "user_id\n" + string.Join('\n', result.Value.Select(item => item.ToString("D")));
            return Results.Text(csv, "text/csv");
        }).RequireAuthorization(Permissions.ExportAudience).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/campaigns/{id:guid}", async (Guid id, CampaignUpdateBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateIntelCampaignCommand(
                id, body.Title, body.Objective, body.SegmentId, body.ControlRate, body.VariantBRate,
                body.FrequencyCapCount, body.FrequencyCapHours, body.MessageTitle, body.MessageBody,
                body.VariantBTitle, body.VariantBBody, body.LandingPath,
                body.BudgetLimit, body.CostPerMessage, body.MinChurnScore, body.MinPropensityScore,
                body.RequireInStockProductId, body.Hypothesis, body.ScheduledAtUtc, body.KpiName,
                body.ConversionWindowDays < 1 ? 14 : body.ConversionWindowDays, body.ScenarioType), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/campaigns/{id:guid}/redirect", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<CampaignLanding> result = await sender.Send(new GetCampaignLandingQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/click", async (Guid id, ClickBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new RecordCampaignClickCommand(id, body.UserId, body.ExecutionId), cancellationToken);
            return result.Match(eventId => Results.Ok(new { id = eventId }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/drafts", async (Guid id, DraftBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateContentDraftCommand(id, body.Title, body.Body), cancellationToken);
            return result.Match(draftId => Results.Ok(new { id = draftId }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/campaigns/{id:guid}/drafts", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedDraft>> result = await sender.Send(new ListContentDraftsQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/process-executions", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new ProcessCampaignExecutionsCommand(), cancellationToken);
            return result.Match(count => Results.Ok(new { processed = count }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/webhooks", async (WebhookBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateOutboundWebhookCommand(body.Name, body.Destination, body.Secret, body.EventsJson), cancellationToken);
            return result.Match(webhookId => Results.Ok(new { id = webhookId }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageWebhooks).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/webhooks", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedWebhook>> result = await sender.Send(new ListWebhooksQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/webhooks/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<ListedWebhook> result = await sender.Send(new GetWebhookQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/webhooks/{id:guid}/toggle", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ToggleOutboundWebhookCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageWebhooks).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/webhooks/{id:guid}/activate", async (Guid id, WebhookStateBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new SetWebhookActiveCommand(id, body.IsActive), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageWebhooks).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/internal/delivery-callback", async (
            CallbackBody body,
            HttpContext httpContext,
            IOptions<MarketingIntelOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(
                new ApplyDeliveryCallbackCommand(body.ExternalId, body.Status, body.Provider, body.ErrorCode),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).AllowAnonymous().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/journeys/{id:guid}", async (Guid id, JourneyUpdateBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateJourneyCommand(id, body.Name, body.Json, body.IsActive), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/journey-runs", async (JourneyRunBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new StartJourneyRunCommand(body.JourneyId, body.UserId), cancellationToken);
            return result.Match(runId => Results.Ok(new { id = runId }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/journey-runs", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedJourneyRun>> result = await sender.Send(new ListJourneyRunsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/journey-runs/{id:guid}/advance", async (Guid id, AdvanceBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new AdvanceJourneyRunCommand(id, body.Step), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/journey-runs/{id:guid}/complete", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CompleteJourneyRunCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/journey-runs/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CancelJourneyRunCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/models", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedModel>> result = await sender.Send(new ListModelsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.View).HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/audit", async (int? take, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedAudit>> result = await sender.Send(new ListAuditQuery(take ?? 50), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/feature-snapshots", async (SnapshotBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CaptureFeatureSnapshotCommand(body.UserId, body.Version, body.ValuesJson), cancellationToken);
            return result.Match(snapshotId => Results.Ok(new { id = snapshotId }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);
    }

    internal sealed class TrackBody
    {
        public string Name { get; init; } = string.Empty;
        public Guid? CustomerId { get; init; }
        public Guid? UserId { get; init; }
        public string? PayloadJson { get; init; }
        public string? EventKey { get; init; }
    }

    internal sealed class ConsentBody
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ConsentDecision Decision { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ConsentPurpose Purpose { get; init; } = ConsentPurpose.Marketing;
    }

    internal sealed class KillBody
    {
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public KillScope Scope { get; init; }
        public bool Blocked { get; init; }
    }

    internal sealed class BlacklistBody
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        public string? Reason { get; init; }
    }

    internal sealed class SegmentBody
    {
        public string Name { get; init; } = string.Empty;
        public string? RuleJson { get; init; }
    }

    internal sealed class MemberBody
    {
        public Guid UserId { get; init; }
    }

    internal sealed class CampaignBody
    {
        public string Title { get; init; } = string.Empty;
        public string? Objective { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
        public Guid? SegmentId { get; init; }
        public decimal ControlRate { get; init; }
        public decimal VariantBRate { get; init; }
        public int FrequencyCapCount { get; init; }
        public int FrequencyCapHours { get; init; }
        public string? MessageTitle { get; init; }
        public string? MessageBody { get; init; }
        public string? VariantBTitle { get; init; }
        public string? VariantBBody { get; init; }
        public decimal? BudgetLimit { get; init; }
        public decimal CostPerMessage { get; init; }
        public decimal? MinChurnScore { get; init; }
        public decimal? MinPropensityScore { get; init; }
        public Guid? RequireInStockProductId { get; init; }
        public string? Hypothesis { get; init; }
        public DateTime? ScheduledAtUtc { get; init; }
        public string? KpiName { get; init; }
        public int ConversionWindowDays { get; init; } = 14;
        public string? ScenarioType { get; init; }
    }

    internal sealed class NamedJsonBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Json { get; init; }
    }

    internal sealed class ExperimentBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Hypothesis { get; init; }
    }

    internal sealed class ScoreBody
    {
        public Guid UserId { get; init; }
        public string ScoreName { get; init; } = string.Empty;
        public decimal Value { get; init; }
    }

    internal sealed class GateBody
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
    }

    internal sealed class PreviewBody
    {
        public Guid? SegmentId { get; init; }
        public string? RuleJson { get; init; }
    }

    internal sealed class CampaignUpdateBody
    {
        public string Title { get; init; } = string.Empty;
        public string? Objective { get; init; }
        public Guid? SegmentId { get; init; }
        public decimal ControlRate { get; init; }
        public decimal VariantBRate { get; init; }
        public int FrequencyCapCount { get; init; }
        public int FrequencyCapHours { get; init; }
        public string? MessageTitle { get; init; }
        public string? MessageBody { get; init; }
        public string? VariantBTitle { get; init; }
        public string? VariantBBody { get; init; }
        public string? LandingPath { get; init; }
        public decimal? BudgetLimit { get; init; }
        public decimal CostPerMessage { get; init; }
        public decimal? MinChurnScore { get; init; }
        public decimal? MinPropensityScore { get; init; }
        public Guid? RequireInStockProductId { get; init; }
        public string? Hypothesis { get; init; }
        public DateTime? ScheduledAtUtc { get; init; }
        public string? KpiName { get; init; }
        public int ConversionWindowDays { get; init; } = 14;
        public string? ScenarioType { get; init; }
    }

    internal sealed class ClickBody
    {
        public Guid? UserId { get; init; }
        public Guid? ExecutionId { get; init; }
    }

    internal sealed class DraftBody
    {
        public string Title { get; init; } = string.Empty;
        public string? Body { get; init; }
    }

    internal sealed class WebhookBody
    {
        public string Name { get; init; } = string.Empty;
        public string Destination { get; init; } = string.Empty;
        public string Secret { get; init; } = string.Empty;
        public string? EventsJson { get; init; }
    }

    internal sealed class CallbackBody
    {
        public string ExternalId { get; init; } = string.Empty;
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public DeliveryStatus Status { get; init; }
        public string? Provider { get; init; }
        public string? ErrorCode { get; init; }
    }

    internal sealed class JourneyUpdateBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Json { get; init; }
        public bool IsActive { get; init; } = true;
    }

    internal sealed class JourneyRunBody
    {
        public Guid JourneyId { get; init; }
        public Guid UserId { get; init; }
    }

    internal sealed class AdvanceBody
    {
        public string? Step { get; init; }
    }

    internal sealed class SnapshotBody
    {
        public Guid UserId { get; init; }
        public string? Version { get; init; }
        public string? ValuesJson { get; init; }
    }

    internal sealed class WebhookStateBody
    {
        public bool IsActive { get; init; }
    }
}
