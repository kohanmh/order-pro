using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.DriverLiabilities;
using OrderPro.Modules.Ordering.Domain.ReturnItems;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts;
using OrderPro.Modules.Ordering.Domain.ReturnReceipts.ReturnReceiptLines;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Ordering.Application.Returns;

internal static class ReturnMaps
{
    public static ReturnStateResponse State(ReturnRequest request, bool replay) =>
        new(
            request.Id,
            OrderingStatusDisplay.ReturnRequest(request.Status),
            RowVersionParser.ToBase64(request.RowVersion),
            replay);

    public static ReturnReceiptResponse Receipt(
        ReturnReceipt receipt,
        IEnumerable<ReturnReceiptLine> lines,
        bool replayed) =>
        new(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.ReturnRequestId,
            receipt.WarehouseId,
            receipt.ReceivedBy,
            receipt.ReceivedAtUtc,
            replayed,
            lines.Select(Line).ToArray());

    public static ReturnReceiptLineResponse Line(ReturnReceiptLine line) =>
        new(
            line.Id,
            line.ReturnItemId,
            line.Quantity,
            OrderingStatusDisplay.ReturnItemCondition(line.InspectedCondition),
            line.OriginalLotId,
            line.ReceivedLotId,
            line.Notes);

    public static DriverLiabilityResponse Liability(DriverLiability liability, bool replayed) =>
        new(
            liability.Id,
            liability.DriverId,
            liability.RouteId,
            liability.OrderLineId,
            liability.ProductId,
            liability.Quantity,
            liability.UnitPriceMinorUnits,
            liability.AmountMinorUnits,
            OrderingStatusDisplay.DriverLiabilityReason(liability.Reason),
            OrderingStatusDisplay.DriverLiability(liability.Status),
            liability.Note,
            RowVersionParser.ToBase64(liability.RowVersion),
            replayed);
}
