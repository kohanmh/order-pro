using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

internal sealed class GetAdminPushCampaignsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminPushCampaignsQuery, PaginatedResult<PushCampaignAdminResponse>>
{
    public async Task<Result<PaginatedResult<PushCampaignAdminResponse>>> Handle(
        GetAdminPushCampaignsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        const string baseSql =
            """
            FROM [engagement].PushCampaigns AS c
            WHERE @Search IS NULL OR @Search = '' OR c.Title LIKE '%' + @Search + '%'
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        int totalCount = await connection.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term });

        string dataSql =
            $"""
            SELECT c.Id, c.Title, c.Body, c.AudienceKind, c.TargetPath, c.MediaObjectKey, c.MediaKind,
                   c.PosterObjectKey, c.LastError, c.Status,
                   c.RecipientCount, c.SubscriptionCount, c.SentCount, c.FailedCount, c.CreatedAtUtc,
                   c.RowVersion, c.AudienceSpecification
            {baseSql}
            ORDER BY c.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PushCampaignAdminRow> rows = (await connection.QueryAsync<PushCampaignAdminRow>(
            dataSql,
            new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize })).AsList();
        var items = rows.Select(PushCampaignAdminMapping.ToResponse).ToList();
        return new PaginatedResult<PushCampaignAdminResponse>(items, page, pageSize, totalCount);
    }
}

internal sealed record PushCampaignAdminRow(
    Guid Id,
    string Title,
    string Body,
    string AudienceKind,
    string TargetPath,
    string? MediaObjectKey,
    string MediaKind,
    string? PosterObjectKey,
    string LastError,
    string Status,
    int RecipientCount,
    int SubscriptionCount,
    int SentCount,
    int FailedCount,
    DateTime CreatedAtUtc,
    byte[] RowVersion,
    string AudienceSpecification);

internal static class PushCampaignAdminMapping
{
    public static PushCampaignAdminResponse ToResponse(PushCampaignAdminRow row)
    {
        Guid[] categories = [];
        Guid[] stores = [];
        Guid? segment = null;
        try
        {
            using var document = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(row.AudienceSpecification) ? "{}" : row.AudienceSpecification);
            JsonElement root = document.RootElement;
            categories = ReadIds(root, "CustomerCategoryIds");
            stores = ReadIds(root, "StoreCategoryIds");
            if (root.TryGetProperty("SegmentId", out JsonElement segmentElement)
                && segmentElement.ValueKind == JsonValueKind.String
                && segmentElement.TryGetGuid(out Guid segmentId))
            {
                segment = segmentId;
            }
        }
        catch (JsonException)
        {
            categories = [];
            stores = [];
            segment = null;
        }

        return new PushCampaignAdminResponse(
            row.Id,
            row.Title,
            row.Body,
            row.AudienceKind,
            row.TargetPath,
            row.MediaObjectKey,
            row.MediaKind ?? nameof(PushMediaKind.None),
            row.PosterObjectKey,
            row.LastError ?? string.Empty,
            row.Status,
            row.RecipientCount,
            row.SubscriptionCount,
            row.SentCount,
            row.FailedCount,
            row.CreatedAtUtc,
            Convert.ToBase64String(row.RowVersion ?? []),
            categories,
            stores,
            segment);
    }

    private static Guid[] ReadIds(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement values) || values.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return values.EnumerateArray()
            .Select(x => x.TryGetGuid(out Guid id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty)
            .ToArray();
    }
}
