using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

namespace OrderPro.Modules.SalesAi.Infrastructure.Briefings.Queries;

internal sealed class GetBriefingsQueryRepository(IDapperQueryExecutor<SalesAiQueryModule> executor) : IGetBriefingsQueryRepository
{
    public async Task<(int TotalCount, List<GetBriefingsRow> Rows)> ReadAsync(GetBriefingsQuery request, int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken)
    {
        const string fromSql =
            """
            FROM [salesai].Briefings AS b
            WHERE (@VisitorUserId IS NULL OR b.VisitorUserId = @VisitorUserId)
              AND (@DayStart IS NULL OR (b.BriefingDate >= @DayStart AND b.BriefingDate < @DayEnd))
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), b.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), b.VisitorUserId) LIKE N'%' + @Search + N'%'
                    OR LOWER(b.Title) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasUserMatch = 1 AND b.VisitorUserId IN @UserIds)
                  )
            """;
        var dayStart = request.Day?.ToDateTime(TimeOnly.MinValue);
        var parameters = new
        {
            request.VisitorUserId,
            DayStart = dayStart,
            DayEnd = dayStart?.AddDays(1),
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "SalesAi.GetBriefings.ExecuteScalarAsync", $"SELECT COUNT(*) {fromSql};", parameters, cancellationToken);

        const string dataSql =
            $"""
            SELECT
                b.[Id] AS {nameof(GetBriefingsRow.Id)},
                b.VisitorUserId,
                b.Title,
                b.MaxDiscountPercent,
                b.RevenueTarget,
                b.BriefingDate,
                b.IsPublished
            {fromSql}
            ORDER BY b.BriefingDate DESC, b.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await executor.QueryAsync<GetBriefingsRow>(QueryConsistency.Strong, "SalesAi.GetBriefings.QueryAsync",
                dataSql,
                parameters, cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
