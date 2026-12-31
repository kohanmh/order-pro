using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Returns;
using OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;
using ReceiptRow = OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts.GetReturnReceiptsQueryHandler.ReceiptRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Returns.Queries;

internal sealed partial class ReturnsQueryRepository
{
    public Task<IReadOnlyList<GetReturnReceiptsQueryHandler.ReceiptRow>> GetReturnReceiptsHeadersAsync(Guid? returnRequestId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                r.Id,
                r.ReceiptNumber,
                r.ReturnRequestId,
                r.WarehouseId,
                r.ReceivedBy,
                r.ReceivedAtUtc
            FROM [ordering].ReturnReceipts AS r
            WHERE (@ReturnRequestId IS NULL OR r.ReturnRequestId = @ReturnRequestId)
            ORDER BY r.ReceivedAtUtc DESC, r.Id DESC;
            """;
        return executor.QueryAsync<GetReturnReceiptsQueryHandler.ReceiptRow>(QueryConsistency.Strong, "ordering.returns.getreturnreceiptsheadersasync", sql, new { ReturnRequestId = returnRequestId }, cancellationToken);
    }
}
