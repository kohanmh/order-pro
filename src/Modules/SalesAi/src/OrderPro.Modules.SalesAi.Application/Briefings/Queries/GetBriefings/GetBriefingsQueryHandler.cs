using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

internal sealed class GetBriefingsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<GetBriefingsQuery, PaginatedResult<BriefingItemResponse>>
{
    public async Task<Result<PaginatedResult<BriefingItemResponse>>> Handle(
        GetBriefingsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string fromSql =
            """
            FROM [salesai].Briefings AS b
            WHERE (@VisitorUserId IS NULL OR b.VisitorUserId = @VisitorUserId)
              AND (@DayStart IS NULL OR (b.BriefingDate >= @DayStart AND b.BriefingDate < @DayEnd))
            """;
        var dayStart = request.Day?.ToDateTime(TimeOnly.MinValue);
        var parameters = new
        {
            request.VisitorUserId,
            DayStart = dayStart,
            DayEnd = dayStart?.AddDays(1),
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                b.Id,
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

        List<BriefingRow> rows = (await connection.QueryAsync<BriefingRow>(
            new CommandDefinition(
                dataSql,
                parameters,
                cancellationToken: cancellationToken))).AsList();

        Guid[] visitorIds = [.. rows.Select(row => row.VisitorUserId).Where(id => id != Guid.Empty).Distinct()];
        IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync(visitorIds, cancellationToken);

        List<BriefingItemResponse> items =
        [
            .. rows.Select(row => new BriefingItemResponse(
                row.Id,
                new BriefingNamedRef(
                    row.VisitorUserId,
                    names.TryGetValue(row.VisitorUserId, out string? name) ? name : string.Empty),
                row.Title,
                row.MaxDiscountPercent,
                row.RevenueTarget,
                DateOnly.FromDateTime(row.BriefingDate),
                row.IsPublished))
        ];

        return new PaginatedResult<BriefingItemResponse>(items, page, pageSize, totalCount);
    }

    private sealed record BriefingRow(
        Guid Id,
        Guid VisitorUserId,
        string Title,
        decimal? MaxDiscountPercent,
        decimal RevenueTarget,
        DateTime BriefingDate,
        bool IsPublished);
}
