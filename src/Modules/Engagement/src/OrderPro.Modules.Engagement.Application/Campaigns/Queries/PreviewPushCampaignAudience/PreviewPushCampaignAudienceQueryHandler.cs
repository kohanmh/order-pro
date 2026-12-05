using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Abstractions.MarketingIntel;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.PreviewPushCampaignAudience;

internal sealed class PreviewPushCampaignAudienceQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomersClient customersClient,
    IMarketingIntelAudience marketingIntel)
    : IQueryHandler<PreviewPushCampaignAudienceQuery, PushCampaignAudiencePreviewResponse>
{
    public async Task<Result<PushCampaignAudiencePreviewResponse>> Handle(
        PreviewPushCampaignAudienceQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT c.Id, c.AudienceKind, c.AudienceSpecification
            FROM [engagement].PushCampaigns AS c
            WHERE c.Id = @Id;
            """;
        CampaignRow? row = await connection.QuerySingleOrDefaultAsync<CampaignRow>(new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<PushCampaignAudiencePreviewResponse>(CampaignErrors.NotFound(request.Id));
        }

        if (!Enum.TryParse(row.AudienceKind, true, out CampaignAudienceKind kind))
        {
            return Result.Failure<PushCampaignAudiencePreviewResponse>(CampaignErrors.InvalidAudience);
        }

        if (kind == CampaignAudienceKind.All)
        {
            // Broadcast preview: exact device count is owned by Notification; expose unknown as 0/0
            // would mislead — return -1 sentinel is avoided; report 0 users with note via subscriptionCount=0.
            return new PushCampaignAudiencePreviewResponse(0, 0);
        }

        Result<IReadOnlyList<Guid>> resolved = await ResolveAsync(kind, row.AudienceSpecification, request.AccessToken, cancellationToken);
        if (resolved.IsFailure)
        {
            return Result.Failure<PushCampaignAudiencePreviewResponse>(resolved.Error);
        }

        int users = resolved.Value.Distinct().Count();
        return new PushCampaignAudiencePreviewResponse(users, users);
    }

    private async Task<Result<IReadOnlyList<Guid>>> ResolveAsync(
        CampaignAudienceKind kind,
        string? audienceSpecification,
        string accessToken,
        CancellationToken cancellationToken)
    {
        Guid[] categories = [];
        Guid[] stores = [];
        Guid? segmentId = null;
        try
        {
            using var document = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(audienceSpecification) ? "{}" : audienceSpecification);
            JsonElement root = document.RootElement;
            categories = ReadIds(root, "CustomerCategoryIds");
            stores = ReadIds(root, "StoreCategoryIds");
            if (root.TryGetProperty("SegmentId", out JsonElement segmentElement)
                && segmentElement.ValueKind == JsonValueKind.String
                && segmentElement.TryGetGuid(out Guid parsed)
                && parsed != Guid.Empty)
            {
                segmentId = parsed;
            }
        }
        catch (JsonException)
        {
            return Result.Success<IReadOnlyList<Guid>>([]);
        }

        if (kind == CampaignAudienceKind.Segment && segmentId is Guid segment)
        {
            return await marketingIntel.GetSegmentUserIdsAsync(segment, accessToken, cancellationToken);
        }

        return await customersClient.ResolveUserIdsAsync(categories, stores, accessToken, cancellationToken);
    }

    private static Guid[] ReadIds(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var ids = new List<Guid>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.TryGetGuid(out Guid id) && id != Guid.Empty)
            {
                ids.Add(id);
            }
        }

        return [.. ids];
    }

    private sealed record CampaignRow(Guid Id, string AudienceKind, string AudienceSpecification);
}
