namespace OrderPro.Modules.Inventory.Domain.Stock;

public static class StockErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Stocks.IdentifiersRequired", "شناسه های محصول و انبار الزامی هستند.");

    public static readonly Error AlreadyExists =
        Error.Problem("Stocks.AlreadyExists", "این محصول قبلاً در این انبار ثبت شده است.");

    public static readonly Error InvalidQuantity =
        Error.Problem("Stocks.InvalidQuantity", "تعداد نامعتبر است.");

    public static readonly Error QuarantineExceedsOnHand =
        Error.Problem("Stocks.QuarantineExceedsOnHand", "موجودی قرنطینه نمی تواند از موجودی فیزیکی بیشتر باشد.");

    public static readonly Error InsufficientAvailable =
        Error.Problem("Stocks.InsufficientAvailable", "موجودی قابل استفاده کافی نیست.");

    public static readonly Error ReleaseExceedsReserved =
        Error.Problem("Stocks.ReleaseExceedsReserved", "مقدار آزادسازی از مقدار رزرو شده بیشتر است.");

    public static readonly Error CommitExceedsReserved =
        Error.Problem("Stocks.CommitExceedsReserved", "مقدار تایید نهایی از مقدار رزرو شده بیشتر است.");

    public static readonly Error AllocationBroken =
        Error.Problem("Stocks.AllocationBroken", "تغییر موجودی باعث اختلال در تخصیص می شود.");

    public static readonly Error InvalidRouteReturn =
        Error.Problem("Stocks.InvalidRouteReturn", "تعداد های مرجوعی مسیر نامعتبر هستند.");

    public static readonly Error ActiveReservations =
        Error.Problem("Stocks.ActiveReservations", "این موجودی دارای رزروهای فعال است.");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Stocks.InvalidIdempotencyKey", "کلید یکتای درخواست الزامی است و حداکثر ۱۸۰ کاراکتر می باشد.");

    public static readonly Error ReservationExpiryInvalid =
        Error.Problem("StockReservations.ExpiryInvalid", "زمان انقضای رزرو باید در آینده باشد.");

    public static readonly Error ReservationNotActive =
        Error.Problem("StockReservations.NotActive", "رزرو فعال نیست.");

    public static readonly Error ReservationNotCommitted =
        Error.Problem("StockReservations.NotCommitted", "رزرو تایید نهایی نشده است.");

    public static readonly Error LotAllocationNotActive =
        Error.Problem("StockReservationLotAllocations.NotActive", "تخصیص لات فعال نیست.");

    public static readonly Error LotAllocationNotCommitted =
        Error.Problem("StockReservationLotAllocations.NotCommitted", "تخصیص لات تایید نهایی نشده است.");

    public static Error NotFound(Guid stockId) =>
        Error.NotFound("Stocks.NotFound", $"موجودی با شناسه {stockId} یافت نشد.");

    public static readonly Error StockNotFound =
        Error.NotFound("Stocks.NotFound", "موجودی یافت نشد.");

    public static readonly Error InvalidCursor =
        Error.Problem("Stocks.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error StoreRequired =
        Error.Problem("Stocks.StoreRequired", "شناسه فروشگاه الزامی است.");

    public static readonly Error BranchRequired =
        Error.Problem("Stocks.BranchRequired", "شعبه معتبر کالا برای بررسی موجودی قابل خرید مشخص نیست.");

    public static readonly Error BranchUnauthorized =
        Error.Problem("Stocks.BranchUnauthorized", "این شعبه برای موجودی قابل خرید این فروشگاه مجاز نیست.");

    public static readonly Error BranchAmbiguous =
        Error.Problem("Stocks.BranchAmbiguous", "شعبه عرضه کالا یکتا نیست و موجودی قابل خرید تعیین نشد.");

    public static readonly Error WarehouseScopeUnknown =
        Error.Problem("Stocks.WarehouseScopeUnknown", "انبار فعال شعبه برای موجودی قابل خرید پیدا نشد.");

    public static readonly Error StoreNotFound =
        Error.NotFound("Stocks.StoreNotFound", "فروشگاه یافت نشد.");

    public static Error ReservationNotFound(Guid reservationId) =>
        Error.NotFound("StockReservations.NotFound", $"رزرو با شناسه {reservationId} یافت نشد.");

    public static readonly Error ReservationLotAllocationIncomplete =
        Error.Problem("StockReservations.LotAllocationIncomplete", "تخصیص لات رزرو کامل نیست.");

    public static readonly Error InvalidTransfer =
        Error.Problem("Stocks.InvalidTransfer", "اطلاعات انتقال نامعتبر است.");

    public static readonly Error InvalidOperation =
        Error.Problem("Stocks.InvalidOperation", "اطلاعات عملیات موجودی نامعتبر است.");

    public static readonly Error OrderItemNotFound =
        Error.NotFound("StockReservations.OrderItemNotFound", "اطلاعات ثبت شده ردیف سفارش یافت نشد.");

    public static readonly Error OrderItemProductMismatch =
        Error.Problem("StockReservations.OrderItemProductMismatch", "محصول رزرو شده با ردیف سفارش مطابقت ندارد.");

    public static readonly Error OrderItemQuantityExceeded =
        Error.Problem("StockReservations.OrderItemQuantityExceeded", "مقدار رزرو از مقدار باقی مانده ردیف سفارش بیشتر است.");

    public static readonly Error OrderingUnavailable =
        Error.Failure("Inventory.OrderingUnavailable", "اطلاعات ثبت شده سفارش بارگذاری نشد.");

    public static readonly Error DistributorReservationProtected =
        Error.Conflict("Inventory.DistributorManagedStock", "موجودی این انبار از طریق همگام سازی شرکت پخش به روزرسانی می شود.");

    public static readonly Error DistributorManagedStock =
        Error.Conflict("Inventory.DistributorManagedStock", "موجودی این انبار از طریق همگام سازی شرکت پخش به روزرسانی می شود.");

    public static readonly Error InsufficientStock =
        Error.Conflict("Inventory.InsufficientStock", "موجودی بعضی کالاها برای ثبت سفارش کافی نیست.");

    public static readonly Error InvalidWarehouse =
        Error.Conflict("Inventory.InvalidWarehouse", "انبار معتبر وجود ندارد.");

    public static readonly Error InvalidBranch =
        Error.Conflict("Inventory.InvalidBranch", "شعبه معتبر نیست.");

    public static readonly Error InvalidOffer =
        Error.Conflict("Inventory.InvalidOffer", "عرضه کالا معتبر نیست.");

    public static readonly Error ReservationConflict =
        Error.Conflict("Inventory.ReservationConflict", "تضاد رزرو موجودی.");

    public static readonly Error ReservationBusy =
        Error.Unavailable("Inventory.ReservationBusy", "قفل موجودی پس از تلاش های محدود دریافت نشد.");

    public static readonly Error SyncUnavailable =
        Error.Unavailable("Inventory.SyncUnavailable", "امکان بررسی معتبر موجودی وجود ندارد.");

    public static readonly Error InvalidSnapshot =
        Error.Problem("Inventory.InvalidSnapshot", "Snapshot نامعتبر است.");

    public static readonly Error DuplicateSnapshotConflict =
        Error.Conflict("Inventory.DuplicateSnapshotConflict", "محتوای تکراری متناقض است.");

    public static readonly Error StaleSnapshot =
        Error.Conflict("Inventory.StaleSnapshot", "Snapshot قدیمی است.");

    public static readonly Error DistributorWarehouseAmbiguous =
        Error.Conflict("Inventory.InvalidWarehouse", "بیش از یک انبار تحت مدیریت شرکت پخش برای این شعبه فعال است.");
}
