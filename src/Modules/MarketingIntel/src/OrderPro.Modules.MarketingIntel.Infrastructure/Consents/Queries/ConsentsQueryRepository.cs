using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;
using OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Consents.Queries;

internal sealed class ConsentsQueryRepository(IDapperQueryExecutor<MarketingIntelQueryModule> executor)
    : IConsentsQueryRepository
{
    public async Task<IReadOnlyList<ListMobileConsentsRow>> ListMobileConsentsAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.RecordedAtUtc
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE c.UserId = @UserId
            ORDER BY c.RecordedAtUtc DESC;
            """;

        IReadOnlyList<ListMobileConsentsRow> rows = await executor.QueryAsync<ListMobileConsentsRow>(
            QueryConsistency.Strong, "MarketingIntel.ListMobileConsents", sql, new { UserId = userId }, cancellationToken);
        return rows;
    }

    public async Task<GetConsentRow?> GetConsentAsync(Guid id, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT
                c.Id,
                c.UserId,
                c.CustomerId,
                c.Destination,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.Source,
                c.Notes,
                c.RecordedAtUtc,
                c.GrantedAtUtc,
                c.RevokedAtUtc
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE c.Id = @Id;
            """;

        GetConsentRow? row = await executor.QuerySingleOrDefaultAsync<GetConsentRow>(
            QueryConsistency.Strong, "MarketingIntel.GetConsent", sql, new { Id = id }, cancellationToken);
        return row;
    }

    public async Task<(int TotalCount, IReadOnlyList<ListConsentsRow> Rows)> ListConsentsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), c.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), c.UserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(c.Destination) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Purpose) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Channel) LIKE N'%' + LOWER(@Search) + N'%'
                    OR LOWER(c.Decision) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND c.UserId IN @UserIds)
                  )
            """;
        var parameters = new
        {
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(
            QueryConsistency.Eventual, "MarketingIntel.ListConsents.Count", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                c.Id,
                c.UserId,
                c.Destination,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.RecordedAtUtc,
                c.GrantedAtUtc,
                c.RevokedAtUtc
            {fromSql}
            ORDER BY c.RecordedAtUtc DESC, c.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        IReadOnlyList<ListConsentsRow> rows = await executor.QueryAsync<ListConsentsRow>(
            QueryConsistency.Eventual, "MarketingIntel.ListConsents", dataSql,
                parameters, cancellationToken);
        return (totalCount, rows);
    }

    public Task<IReadOnlyList<ListConsentsRow>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT Id, UserId, Destination, Purpose, Channel, Decision, RecordedAtUtc, GrantedAtUtc, RevokedAtUtc
            FROM [marketingintel].[ConsentRecords]
            WHERE UserId = @UserId
            ORDER BY RecordedAtUtc DESC;
            """;
        return executor.QueryAsync<ListConsentsRow>(
            QueryConsistency.Strong, "MarketingIntel.ListConsentsForUser", sql, new { UserId = userId }, cancellationToken);
    }

    public Task<string?> GetLatestDecisionAsync(Guid? userId, string destination, IntelChannel channel, ConsentPurpose purpose, CancellationToken cancellationToken)
    {
        const string sql =
            """
            SELECT TOP (1) Decision
            FROM [marketingintel].[ConsentRecords]
            WHERE Channel = @Channel AND Purpose = @Purpose
                AND ((@UserId IS NOT NULL AND UserId = @UserId) OR (@UserId IS NULL AND Destination = @Destination))
            ORDER BY RecordedAtUtc DESC;
            """;
        return executor.QuerySingleOrDefaultAsync<string>(
            QueryConsistency.Strong, "MarketingIntel.GetLatestDecision", sql, new { UserId = userId, Destination = destination, Channel = channel.ToString(), Purpose = purpose.ToString() }, cancellationToken);
    }
}
