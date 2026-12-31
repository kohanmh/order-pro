using OrderPro.Modules.Ordering.Application.Returns.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns.Queries.GetReturnReceipts;

internal sealed class GetReturnReceiptsQueryHandler(IReturnsQueryRepository repository)
    : IQueryHandler<GetReturnReceiptsQuery, IReadOnlyList<ReturnReceiptResponse>>
{
    public async Task<Result<IReadOnlyList<ReturnReceiptResponse>>> Handle(
        GetReturnReceiptsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ReceiptRow> receipts = await repository.GetReturnReceiptsHeadersAsync(request.ReturnRequestId, cancellationToken);
        if (receipts.Count == 0)
        {
            return Array.Empty<ReturnReceiptResponse>();
        }

        Guid[] receiptIds = receipts.Select(x => x.Id).ToArray();

        IReadOnlyList<LineRow> lines = await repository.GetReturnReceiptsLinesAsync(receiptIds, cancellationToken);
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

    internal sealed record ReceiptRow(
        Guid Id,
        string ReceiptNumber,
        Guid ReturnRequestId,
        Guid WarehouseId,
        Guid ReceivedBy,
        DateTime ReceivedAtUtc);

    internal sealed record LineRow(
        Guid Id,
        Guid ReturnReceiptId,
        Guid ReturnItemId,
        int Quantity,
        string InspectedCondition,
        Guid OriginalLotId,
        Guid ReceivedLotId,
        string Notes);
}
