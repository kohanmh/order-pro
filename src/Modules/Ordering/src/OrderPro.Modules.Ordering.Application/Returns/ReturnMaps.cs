using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Domain.Returns;

namespace OrderPro.Modules.Ordering.Application.Returns;

internal static class ReturnMaps
{
    public static ReturnStateResponse State(ReturnRequest request, bool replay) =>
        new(
            request.Id,
            request.Status,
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
            line.InspectedCondition.ToString(),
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
            liability.Reason.ToString(),
            liability.Status.ToString(),
            liability.Note,
            RowVersionParser.ToBase64(liability.RowVersion),
            replayed);
}
