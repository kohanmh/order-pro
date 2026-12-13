namespace OrderPro.Modules.Inventory.Domain.RouteReturns;

public static class RouteReturnErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("RouteReturns.IdentifiersRequired", "شناسه های مرجوعی مسیر الزامی هستند.");

    public static readonly Error InvalidQuantity =
        Error.Problem("RouteReturns.InvalidQuantity", "تعداد های مرجوعی مسیر نامعتبر هستند.");

    public static readonly Error InvalidText =
        Error.Problem("RouteReturns.InvalidText", "متن مرجوعی مسیر نامعتبر است.");

    public static readonly Error RequiresCommittedReservation =
        Error.Problem("RouteReturns.RequiresCommittedReservation", "مرجوعی مسیر نیازمند یک رزرو قطعی شده است.");

    public static readonly Error OriginalLotNotFound =
        Error.Problem("RouteReturns.OriginalLotNotFound", "محفظه (Lot) اصلی مرجوعی مسیر یافت نشد.");

    public static readonly Error ExceedsAllocation =
        Error.Problem("RouteReturns.ExceedsAllocation", "مرجوعی مسیر از تخصیص محفظه قطعی شده فراتر می رود.");

    public static readonly Error StockLotMismatch =
        Error.Problem("RouteReturns.StockLotMismatch", "محفظه موجودی با مرجوعی مسیر مطابقت ندارد.");

    public static readonly Error DamagedLotNotQuarantined =
        Error.Problem("RouteReturns.DamagedLotNotQuarantined", "محفظه آسیب دیده در قرنطینه قرار ندارد.");

    public static readonly Error RouteNotFound =
        Error.NotFound("RouteReturns.RouteNotFound", "مسیر تحویل یافت نشد.");

    public static readonly Error ShipmentItemNotFound =
        Error.NotFound("RouteReturns.ShipmentItemNotFound", "قلم مرسوله یافت نشد.");

    public static readonly Error RouteShipmentMismatch =
        Error.Problem("RouteReturns.RouteShipmentMismatch", "مسیر مالک این قلم مرسوله نیست.");

    public static readonly Error NotDelivered =
        Error.Problem("RouteReturns.NotDelivered", "قلم مرسوله تحویل داده نشده است.");

    public static readonly Error ReservationOrderMismatch =
        Error.Problem("RouteReturns.ReservationOrderMismatch", "رزرو با ردیف سفارش مرسوله مطابقت ندارد.");

    public static readonly Error LotSnapshotRejected =
        Error.Problem("RouteReturns.LotSnapshotRejected", "اطلاعات ثبت شده (Snapshot) محفظه با تخصیص مطابقت ندارد.");
}