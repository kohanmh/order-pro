using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal sealed class GetCycleCountsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCycleCountsQuery, PaginatedResult<CycleCountResponse>>
{
    public async Task<Result<PaginatedResult<CycleCountResponse>>> Handle(
        GetCycleCountsQuery request,
        CancellationToken cancellationToken)
    {

        (int page, int pageSize, _) = PagingNormalizer.Normalize(
           request.Page,
           request.PageSize,
           "");
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        var filter = new { request.Status, request.WarehouseId };
        const string fromSql =
            """
            FROM [inventory].CycleCounts AS c
            INNER JOIN [inventory].Warehouses AS w ON w.Id = c.WarehouseId
            WHERE (@Status IS NULL OR c.Status = @Status)
              AND (@WarehouseId IS NULL OR c.WarehouseId = @WarehouseId)
            """;

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {fromSql}", filter, cancellationToken: cancellationToken));
        List<CountRow> rows = (await connection.QueryAsync<CountRow>(new CommandDefinition(
            $"""
            SELECT
                c.Id, c.CountNumber, c.WarehouseId, c.Status, c.CountedAtUtc, c.PostedAtUtc,
                (SELECT COUNT(*) FROM [inventory].CycleCountLines l WHERE l.CycleCountId = c.Id) AS LineCount,
                c.RowVersion,
                w.Name AS WarehouseName
            {fromSql}
            ORDER BY c.CountedAtUtc DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """,
            new { request.Status, request.WarehouseId, Offset = (page - 1) * pageSize, PageSize = pageSize }, cancellationToken: cancellationToken))).AsList();

        return new PaginatedResult<CycleCountResponse>([.. rows.Select(x => Map(x))], page, pageSize, totalCount);
    }

    internal static CycleCountResponse Map(CountRow row, bool replayed = false) =>
        new(row.Id, row.CountNumber, row.WarehouseId, row.Status, row.CountedAtUtc, row.PostedAtUtc, row.LineCount,
            Convert.ToBase64String(row.RowVersion), replayed,
            new CycleCountNamedRef(row.WarehouseId, row.WarehouseName ?? string.Empty));

    internal static CycleCountResponse Map(CycleCount count, int lineCount, bool replayed) =>
        new(count.Id, count.CountNumber, count.WarehouseId, count.Status.ToString(), count.CountedAtUtc,
            count.PostedAtUtc, lineCount, Convert.ToBase64String(count.RowVersion ?? []), replayed);

    internal sealed record CountRow(
        Guid Id, string CountNumber, Guid WarehouseId, string Status, DateTime CountedAtUtc,
        DateTime? PostedAtUtc, int LineCount, byte[] RowVersion, string? WarehouseName = null);
}
