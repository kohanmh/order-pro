using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;

internal sealed class GetReturnReceiptsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetReturnReceiptsQuery, IReadOnlyList<ReturnReceiptResponse>>
{
    public async Task<Result<IReadOnlyList<ReturnReceiptResponse>>> Handle(
        GetReturnReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string receiptSql =
            """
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

        List<ReceiptRow> receipts = (await connection.QueryAsync<ReceiptRow>(
            new CommandDefinition(receiptSql, new { request.ReturnRequestId }, cancellationToken: cancellationToken))).AsList();
        if (receipts.Count == 0)
        {
            return Array.Empty<ReturnReceiptResponse>();
        }

        Guid[] receiptIds = receipts.Select(x => x.Id).ToArray();
        const string lineSql =
            """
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

        List<LineRow> lines =
            (await connection.QueryAsync<LineRow>(new CommandDefinition(lineSql, new { ReceiptIds = receiptIds }, cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, LineRow> grouped = lines.ToLookup(x => x.ReturnReceiptId);

        return receipts.Select(receipt => new ReturnReceiptResponse(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.ReturnRequestId,
            receipt.WarehouseId,
            receipt.ReceivedBy,
            receipt.ReceivedAtUtc,
            false,
            grouped[receipt.Id].Select(line => new ReturnReceiptLineResponse(
                line.Id,
                line.ReturnItemId,
                line.Quantity,
                line.InspectedCondition,
                line.OriginalLotId,
                line.ReceivedLotId,
                line.Notes)).ToArray())).ToArray();
    }

    private sealed record ReceiptRow(
        Guid Id,
        string ReceiptNumber,
        Guid ReturnRequestId,
        Guid WarehouseId,
        Guid ReceivedBy,
        DateTime ReceivedAtUtc);

    private sealed record LineRow(
        Guid Id,
        Guid ReturnReceiptId,
        Guid ReturnItemId,
        int Quantity,
        string InspectedCondition,
        Guid OriginalLotId,
        Guid ReceivedLotId,
        string Notes);
}
