using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.PublicApi;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

internal sealed class GetBriefingsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IIdentityUserDirectoryApi identity) : IQueryHandler<GetBriefingsQuery, PaginatedResult<BriefingItemResponse>>
{
    public async Task<Result<PaginatedResult<BriefingItemResponse>>> Handle(
        GetBriefingsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        if (search is not null)
        {
            matchedUserIds =
            [
                .. (await identity.SearchUserIdsAsync(search, cancellationToken))
                    .Where(id => id != Guid.Empty)
                    .Distinct()
            ];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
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

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(*) {fromSql};", parameters, cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                b.[Id] AS {nameof(BriefingRow.Id)},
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
