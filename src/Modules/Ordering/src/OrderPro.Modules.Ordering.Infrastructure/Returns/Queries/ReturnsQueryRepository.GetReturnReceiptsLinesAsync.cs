using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;
using LineRow = OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts.GetReturnReceiptsQueryHandler.LineRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns.Queries;

internal sealed partial class ReturnsQueryRepository
{
    public Task<IReadOnlyList<GetReturnReceiptsQueryHandler.LineRow>> GetReturnReceiptsLinesAsync(Guid[] receiptIds, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                l.Id,
                l.ReturnReceiptId,
                l.ReturnItemId,
                l.Quantity,
                l.InspectedCondition,
                l.OriginalLotId,
                l.ReceivedLotId,
                l.Notes
            FROM [ordering].ReturnReceiptLines AS l
            WHERE l.ReturnReceiptId IN @ReceiptIds
            ORDER BY l.Id;
            """;
        return executor.QueryAsync<GetReturnReceiptsQueryHandler.LineRow>(QueryConsistency.Strong, "ordering.returns.getreturnreceiptslinesasync", sql, new { ReceiptIds = receiptIds }, cancellationToken);
    }
}
