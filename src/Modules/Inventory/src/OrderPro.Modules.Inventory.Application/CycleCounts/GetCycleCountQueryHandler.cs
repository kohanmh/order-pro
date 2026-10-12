using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Inventory.Domain.Documents;

namespace OrderPro.Modules.Inventory.Application.CycleCounts;

internal sealed class GetCycleCountQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetCycleCountQuery, CycleCountDetailResponse>
{
    public async Task<Result<CycleCountDetailResponse>> Handle(
        GetCycleCountQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        GetCycleCountsQueryHandler.CountRow? header =
            await connection.QuerySingleOrDefaultAsync<GetCycleCountsQueryHandler.CountRow>(
                """
                SELECT c.Id, c.CountNumber, c.WarehouseId, c.Status, c.CountedAtUtc, c.PostedAtUtc,
                       (SELECT COUNT(*) FROM [inventory].CycleCountLines l WHERE l.CycleCountId = c.Id) AS LineCount,
                       c.RowVersion
                FROM [inventory].CycleCounts AS c
                WHERE c.Id = @CycleCountId;
                """,
                new { request.CycleCountId });

        if (header is null)
        {
            return Result.Failure<CycleCountDetailResponse>(InventoryDocumentErrors.CycleCountNotFound(request.CycleCountId));
        }

        List<CycleCountLineResponse> lines = (await connection.QueryAsync<CycleCountLineResponse>(
            """
            SELECT l.Id, l.LotId, l.CountedQuantity, l.SystemQuantity, l.VarianceQuantity, l.Reason
            FROM [inventory].CycleCountLines AS l
            WHERE l.CycleCountId = @CycleCountId;
            """,
            new { request.CycleCountId })).AsList();

        return new CycleCountDetailResponse(GetCycleCountsQueryHandler.Map(header), lines);
    }
}
