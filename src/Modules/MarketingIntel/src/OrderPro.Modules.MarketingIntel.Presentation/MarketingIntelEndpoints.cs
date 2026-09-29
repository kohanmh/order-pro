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
            Result<Guid> result = await sender.Send(new TrackCustomerEventCommand(body.Name, body.CustomerId, body.UserId, body.PayloadJson), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/events", async (int? take, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedEvent>> result = await sender.Send(new ListEventsQuery(take ?? 50), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/consents", async (ConsentBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new RecordConsentCommand(body.UserId, body.Destination, body.Channel, body.Decision), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/consents", async (int? take, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedConsent>> result = await sender.Send(new ListConsentsQuery(take ?? 50), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/customer-360/{userId:guid}", async (Guid userId, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Customer360> result = await sender.Send(new GetCustomer360Query(userId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPut("marketing-intel/kill-switch", async (KillBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new SetKillSwitchCommand(body.Scope, body.Blocked), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/kill-switch", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedKillSwitch>> result = await sender.Send(new ListKillSwitchesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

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
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/segments/{id:guid}/members", async (Guid id, MemberBody body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new AddSegmentMemberCommand(id, body.UserId), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/segments", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedSegment>> result = await sender.Send(new ListSegmentsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapGet("marketing-intel/campaigns", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedCampaign>> result = await sender.Send(new ListCampaignsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns", async (CampaignBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(new CreateIntelCampaignCommand(
                body.Title, body.Objective, body.Channel, body.SegmentId, body.ControlRate, body.VariantBRate,
                body.FrequencyCapCount, body.FrequencyCapHours, body.MessageTitle, body.MessageBody,
                body.VariantBTitle, body.VariantBBody, claims.GetUserId()), cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/submit", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new SubmitIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/approve", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ApproveIntelCampaignCommand(id, claims.GetUserId()), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/launch", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new LaunchIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

        app.MapPost("marketing-intel/campaigns/{id:guid}/stop", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new StopIntelCampaignCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.MarketingIntel);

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
    }

    internal sealed class TrackBody
    {
        public string Name { get; init; } = string.Empty;
        public Guid? CustomerId { get; init; }
        public Guid? UserId { get; init; }
        public string? PayloadJson { get; init; }
    }

    internal sealed class ConsentBody
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ConsentDecision Decision { get; init; }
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
}
