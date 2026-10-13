using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using OrderPro.Modules.MarketingIntel.Domain;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class IntelligenceAdminEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder admin = app.MapGroup("intelligence/admin")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.MarketingIntel);

        admin.MapGet("dashboard", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new GetIntelDashboardQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPut("kill-switch", async (KillAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!TryScope(body.Channel, out KillScope scope))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result result = await sender.Send(new SetKillSwitchCommand(scope, body.Killed), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageKillSwitch);

        admin.MapGet("customers/{id:guid}/360", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new GetCustomer360Query(id), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapGet("automation/campaigns", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListCampaignsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("automation/campaigns", async (CampaignAdminBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!TryChannel(body.Channel, out IntelChannel channel))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result<Guid> result = await sender.Send(new CreateIntelCampaignCommand(
                body.Title,
                body.Objective,
                channel,
                body.SegmentId,
                body.ControlRate,
                body.VariantBRate,
                body.FrequencyCapCount,
                body.FrequencyCapHours,
                body.MessageTitle,
                body.MessageBody,
                body.VariantBTitle,
                body.VariantBBody,
                claims.GetUserId(),
                body.BudgetLimit,
                body.CostPerMessage,
                body.MinChurnScore,
                body.MinPropensityScore,
                body.RequireInStockProductId,
                body.Hypothesis,
                body.ScheduledAtUtc,
                body.KpiName,
                body.ConversionWindowDays < 1 ? 14 : body.ConversionWindowDays,
                body.ScenarioType), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageCampaigns);

        admin.MapGet("automation/campaigns/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new GetCampaignQuery(id), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPut("automation/campaigns/{id:guid}", async (Guid id, CampaignAdminUpdate body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateIntelCampaignCommand(
                id, body.Title, body.Objective, body.SegmentId, body.ControlRate, body.VariantBRate,
                body.FrequencyCapCount, body.FrequencyCapHours, body.MessageTitle, body.MessageBody,
                body.VariantBTitle, body.VariantBBody, null,
                body.BudgetLimit, body.CostPerMessage, body.MinChurnScore, body.MinPropensityScore,
                body.RequireInStockProductId, body.Hypothesis, body.ScheduledAtUtc, body.KpiName,
                body.ConversionWindowDays < 1 ? 14 : body.ConversionWindowDays, body.ScenarioType), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns);

        admin.MapPost("automation/campaigns/{id:guid}/transition", async (
            Guid id,
            TransitionBody body,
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
        }).RequireAuthorization();

        admin.MapGet("automation/journeys", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListJourneysQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("automation/journeys", async (JourneyAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CreateJourneyCommand(body.Name, body.ConfigJson), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapPut("automation/journeys/{id:guid}", async (Guid id, JourneyAdminUpdate body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateJourneyCommand(id, body.Name, body.ConfigJson, body.IsActive), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem));

        admin.MapPost("automation/journey-runs", async (JourneyRunAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new StartJourneyRunCommand(body.JourneyId, body.UserId), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapPost("automation/journey-runs/{id:guid}/advance", async (Guid id, AdvanceAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = body.Exit
                ? await sender.Send(new CompleteJourneyRunCommand(id), cancellationToken)
                : await sender.Send(new AdvanceJourneyRunCommand(id, body.CurrentNode), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });

        admin.MapGet("automation/experiments", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListExperimentsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem));

        admin.MapPost("automation/experiments", async (ExperimentAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CreateExperimentCommand(body.Name, body.Hypothesis), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapPost("automation/experiments/{id:guid}/transition", async (Guid id, TransitionBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new TransitionExperimentCommand(id, body.Action ?? string.Empty), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem));

        admin.MapPost("automation/content", async (ContentAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            if (body.CampaignId is not Guid campaignId)
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result<Guid> result = await sender.Send(new CreateContentDraftCommand(campaignId, body.Title, body.Body), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        });

        admin.MapPost("automation/content/{id:guid}/approve", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
            (await sender.Send(new ApproveContentDraftCommand(id, claims.GetUserId()), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageCampaigns);

        admin.MapGet("models", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListModelsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("models", async (ModelAdminBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(
                new RegisterModelCommand(
                    body.Name,
                    body.Version ?? string.Empty,
                    body.MetricsJson,
                    body.FeatureSchemaJson,
                    claims.GetUserId(),
                    body.Notes),
                cancellationToken)).Match(id => Results.Ok(new { id }), ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("models/{id:guid}/transition", async (Guid id, TransitionBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new TransitionModelCommand(id, body.Action ?? string.Empty), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapGet("rfm", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListRfmQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("rfm/recompute", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new RecomputeRfmCommand(), cancellationToken))
                .Match(count => Results.Ok(new { computed = count }), ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("scores/recompute", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new RecomputeRfmCommand(), cancellationToken))
                .Match(count => Results.Ok(new { computed = count }), ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapGet("segments", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListSegmentsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("segments", async (SegmentAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CreateSegmentCommand(body.Name, body.QueryDefinition), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem))
            .RequireAuthorization(Permissions.RunSegments);

        admin.MapPut("segments/{id:guid}", async (Guid id, SegmentAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateSegmentCommand(id, body.Name, body.QueryDefinition), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.RunSegments);

        admin.MapPost("segments/{id:guid}/preview", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new PreviewSegmentCommand(id, null), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.RunSegments);

        admin.MapPost("segments/{id:guid}/materialize", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new MaterializeSegmentCommand(id), cancellationToken))
                .Match(count => Results.Ok(new { added = count }), ApiResults.Problem))
            .RequireAuthorization(Permissions.RunSegments);

        admin.MapGet("segments/{id:guid}/export", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(new ListSegmentMembersQuery(id), cancellationToken);
            if (result.IsFailure)
            {
                return ApiResults.Problem(Result.Failure(result.Error));
            }

            string csv = "user_id\n" + string.Join('\n', result.Value.Select(item => item.ToString("D")));
            return Results.Text(csv, "text/csv");
        }).RequireAuthorization(Permissions.ExportAudience);

        admin.MapGet("blacklist", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListBlacklistQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("blacklist", async (BlacklistAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CreateBlacklistCommand(body.UserId, body.MobileHash, body.Reason), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapPut("blacklist/{id:guid}/state", async (Guid id, BlacklistStateBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new SetBlacklistActiveCommand(id, body.IsActive), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem));

        admin.MapGet("events", async (int? limit, string? eventType, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListEventsQuery(limit ?? 50, eventType), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapGet("consents", async (int? limit, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListConsentsQuery(limit ?? 50), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("consents", async (ConsentAdminBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            if (!TryChannel(body.Channel, out IntelChannel channel)
                || !Enum.TryParse(body.Decision, ignoreCase: true, out ConsentDecision decision)
                || !Enum.TryParse(body.Purpose ?? "Marketing", ignoreCase: true, out ConsentPurpose purpose))
            {
                return ApiResults.Problem(Result.Failure(MarketingIntelErrors.Invalid));
            }

            Result<Guid> result = await sender.Send(
                new RecordConsentCommand(body.UserId, body.Destination, channel, decision, purpose),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization(Permissions.View);

        admin.MapGet("webhooks", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListWebhooksQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapGet("webhooks/{id:guid}", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new GetWebhookQuery(id), cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.View);

        admin.MapPost("webhooks", async (WebhookAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CreateOutboundWebhookCommand(body.Name, body.Destination, body.Secret, body.EventsJson), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageWebhooks);

        admin.MapPut("webhooks/{id:guid}/activate", async (Guid id, WebhookStateBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new SetWebhookActiveCommand(id, body.IsActive), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageWebhooks);

        admin.MapPost("webhooks/{id:guid}/toggle", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ToggleOutboundWebhookCommand(id), cancellationToken))
                .Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageWebhooks);

        admin.MapPost("features/snapshots", async (SnapshotAdminBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CaptureFeatureSnapshotCommand(body.CustomerId, body.Version, body.ValuesJson), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapGet("records/{kind}", async (string kind, ISender sender, CancellationToken cancellationToken) =>
            kind switch
            {
                "journey-runs" => (await sender.Send(new ListJourneyRunsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem),
                "scores" => (await sender.Send(new ListAllScoresQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem),
                "audits" => (await sender.Send(new ListAuditQuery(50), cancellationToken)).Match(Results.Ok, ApiResults.Problem),
                _ => (await sender.Send(new ListOperationalRecordsQuery(kind), cancellationToken)).Match(Results.Ok, ApiResults.Problem)
            }).RequireAuthorization(Permissions.View);
    }

    private static bool TryChannel(string? value, out IntelChannel channel) =>
        Enum.TryParse(value, ignoreCase: true, out channel);

    private static bool TryScope(string? value, out KillScope scope)
    {
        if (string.Equals(value, "push", StringComparison.OrdinalIgnoreCase))
        {
            scope = KillScope.Push;
            return true;
        }

        return Enum.TryParse(value, ignoreCase: true, out scope);
    }

    internal sealed class KillAdminBody
    {
        public string? Channel { get; init; }
        public bool Killed { get; init; }
    }

    internal sealed class CampaignAdminBody
    {
        public string Title { get; init; } = string.Empty;
        public string? Objective { get; init; }
        public string? Channel { get; init; }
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

    internal sealed class CampaignAdminUpdate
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

    internal sealed class TransitionBody
    {
        public string? Action { get; init; }
    }

    internal sealed class JourneyAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string? ConfigJson { get; init; }
    }

    internal sealed class JourneyAdminUpdate
    {
        public string Name { get; init; } = string.Empty;
        public string? ConfigJson { get; init; }
        public bool IsActive { get; init; } = true;
    }

    internal sealed class JourneyRunAdminBody
    {
        public Guid JourneyId { get; init; }
        public Guid UserId { get; init; }
    }

    internal sealed class AdvanceAdminBody
    {
        public string? CurrentNode { get; init; }
        public bool Exit { get; init; }
    }

    internal sealed class ExperimentAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Hypothesis { get; init; }
    }

    internal sealed class ContentAdminBody
    {
        public Guid? CampaignId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Body { get; init; }
    }

    internal sealed class ModelAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string? Version { get; init; }
        public string? MetricsJson { get; init; }
        public string? FeatureSchemaJson { get; init; }
        public string? Notes { get; init; }
    }

    internal sealed class ConsentAdminBody
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        public string? Channel { get; init; }
        public string? Decision { get; init; }
        public string? Purpose { get; init; }
    }

    internal sealed class WebhookAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string Destination { get; init; } = string.Empty;
        public string Secret { get; init; } = string.Empty;
        public string? EventsJson { get; init; }
    }

    internal sealed class WebhookStateBody
    {
        public bool IsActive { get; init; }
    }

    internal sealed class SegmentAdminBody
    {
        public string Name { get; init; } = string.Empty;
        public string? QueryDefinition { get; init; }
    }

    internal sealed class BlacklistAdminBody
    {
        public Guid? UserId { get; init; }
        public string? MobileHash { get; init; }
        public string? Reason { get; init; }
    }

    internal sealed class BlacklistStateBody
    {
        public bool IsActive { get; init; }
    }

    internal sealed class SnapshotAdminBody
    {
        public Guid CustomerId { get; init; }
        public string? Version { get; init; }
        public string? ValuesJson { get; init; }
    }
}
