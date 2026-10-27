using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Orders;

public static class OrderErrors
{
    public static Error NotFound(Guid orderId) =>
        Error.NotFound("Orders.NotFound", $"سفارش با شناسه {orderId} پیدا نشد");

    public static Error ItemNotFound(Guid orderItemId) =>
        Error.NotFound("Orders.ItemNotFound", $"آیتم سفارش با شناسه {orderItemId} پیدا نشد");

    public static readonly Error CustomerRequired =
        Error.Problem("Orders.CustomerRequired", "شناسه مشتری الزامی است");

 public static readonly Error EmptyOrder =
        Error.Problem("Orders.EmptyOrder","ثبت سفارش خالی امکان پذیر نیست.");

    public static readonly Error InvalidTransition =
        Error.Problem("Orders.InvalidTransition", "تغییر وضعیت سفارش نامعتبر است");

    public static readonly Error OnlyDraftCanSubmit =
        Error.Problem("Orders.OnlyDraftCanSubmit", "فقط سفارش در وضعیت پیش نویس قابل ثبت است.");


    public static readonly Error LineIdentifiersRequired =
        Error.Problem("Orders.LineIdentifiersRequired", "شناسه های اقلام سفارش الزامی هستند");

    public static readonly Error QuantityMustBePositive =
        Error.Problem("Orders.QuantityMustBePositive", "تعداد باید بیشتر از صفر باشد");

    public static readonly Error PriceSnapshotNotEffective =
        Error.Problem("Orders.PriceSnapshotNotEffective", "قیمت ذخیره شده باید در زمان ثبت سفارش معتبر باشد.");

    public static readonly Error CurrencyMismatch =
        Error.Problem("Orders.CurrencyMismatch", "تمام اقلام سفارش باید دارای ارز یکسان باشند");

    public static readonly Error DuplicateLine =
        Error.Problem("Orders.DuplicateLine", "آیتمی با همین شناسه قبلاً در سفارش وجود دارد");

    public static readonly Error NegativePrice =
        Error.Problem("Orders.NegativePrice", "قیمت واحد نمیتواند منفی باشد.");

    public static readonly Error FulfillmentInconsistent =
        Error.Problem("Orders.FulfillmentInconsistent", "وضعیت تأمین آیتم سفارش ناسازگار است");

    public static readonly Error FulfillmentAlreadyRecorded =
        Error.Problem("Orders.FulfillmentAlreadyRecorded", "تأمین آیتم سفارش قبلاً ثبت شده است");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Orders.ConcurrencyConflict", "سفارش از زمان بارگذاری تغییر کرده است");

    public static readonly Error Conflict =
        Error.Conflict("Orders.Conflict","ذخیره سفارش امکان پذیر نبود.");

    public static readonly Error StoreRequired =
        Error.Problem("Orders.StoreRequired", "وجود یک فروشگاه فعال الزامی است");

    public static readonly Error NotesTooLong =
        Error.Problem("Orders.NotesTooLong", "یادداشت های سفارش بیش از حد طولانی هستند.");

    public static readonly Error InvalidCursor =
        Error.Problem("Orders.InvalidCursor", "مقدار Cursor نامعتبر است");

    public static readonly Error InvalidSearchStatus =
        Error.Problem("Orders.InvalidSearchStatus", "فیلتر وضعیت جستجو نامعتبر است");
}
