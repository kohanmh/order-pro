using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;

internal sealed class GetAdminSegmentsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<GetAdminSegmentsQuery, PaginatedResult<AdminSegmentItemResponse>>
{
    public async Task<Result<PaginatedResult<AdminSegmentItemResponse>>> Handle(
        GetAdminSegmentsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 10,
            > 100 => 100,
            _ => request.PageSize
        };
        string term = (request.SearchTerm ?? string.Empty).Trim();
        if (term.Length > 100)
        {
            term = term[..100];
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string filters =
            """
            FROM [marketingintel].[Segments] AS s
            WHERE (@Search IS NULL OR @Search = '' OR LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%')
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                $"SELECT COUNT(*) {filters};",
                new { Search = term },
                cancellationToken: cancellationToken));

        const string dataSql =
            $"""
            SELECT
                s.Id,
                s.Name,
                s.OwnerId,
                s.Version,
                s.IsActive,
                s.CreatedAtUtc
            {filters}
            ORDER BY s.CreatedAtUtc DESC, s.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<SegmentRow> rows = (await connection.QueryAsync<SegmentRow>(
            new CommandDefinition(
                dataSql,
                new { Search = term, Offset = (page - 1) * pageSize, PageSize = pageSize },
                cancellationToken: cancellationToken))).AsList();

        IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync(
            [.. rows.Where(row => row.OwnerId is Guid).Select(row => row.OwnerId!.Value)],
            cancellationToken);

        List<AdminSegmentItemResponse> items = [.. rows.Select(row => Map(row, names))];
        return new PaginatedResult<AdminSegmentItemResponse>(items, page, pageSize, totalCount);
    }

    private static AdminSegmentItemResponse Map(SegmentRow row, IReadOnlyDictionary<Guid, string> names)
    {
        NamedRef? owner = null;
        if (row.OwnerId is Guid ownerId)
        {
            names.TryGetValue(ownerId, out string? name);
            owner = new NamedRef(ownerId, name ?? string.Empty);
        }

        return new AdminSegmentItemResponse(row.Id, row.Name, owner, row.Version, row.IsActive, row.CreatedAtUtc);
    }

    private sealed record SegmentRow(
        Guid Id,
        string Name,
        Guid? OwnerId,
        int Version,
        bool IsActive,
        DateTime CreatedAtUtc);
}
