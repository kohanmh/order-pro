using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Idempotency;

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
            WHERE (@Search IS NULL OR @Search = '' OR c.Title LIKE '%' + @Search + '%')
              AND (@Status IS NULL OR c.Status = @Status)
              AND (@CreatedFromUtc IS NULL OR c.CreatedAtUtc >= @CreatedFromUtc)
              AND (@CreatedToUtc IS NULL OR c.CreatedAtUtc < DATEADD(day, 1, @CreatedToUtc))
            """;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {baseSql};",
            new { Search = term, Status = request.Status, CreatedFromUtc = request.CreatedFromUtc, CreatedToUtc = request.CreatedToUtc }, cancellationToken: cancellationToken));

        string dataSql =
            $"""
            SELECT
                c.Id,
                c.Title,
                c.AudienceKind,
                c.MediaKind,
                c.Status,
                c.RecipientCount,
                c.SubscriptionCount,
                c.SentCount,
                c.FailedCount,
                c.CreatedAtUtc,
                c.RowVersion
            {baseSql}
            ORDER BY c.CreatedAtUtc DESC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<PushCampaignAdminRow> rows = (await connection.QueryAsync<PushCampaignAdminRow>(new CommandDefinition(
            dataSql,
            new { Search = term, Status = request.Status, CreatedFromUtc = request.CreatedFromUtc, CreatedToUtc = request.CreatedToUtc, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();
        var items = rows.Select(PushCampaignAdminMapping.ToResponse).ToList();
        return new PaginatedResult<PushCampaignAdminResponse>(items, page, pageSize, totalCount);
    }
}
