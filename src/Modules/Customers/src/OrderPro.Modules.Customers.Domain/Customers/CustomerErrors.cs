namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CustomerErrors
{
    public static Error NotFound(Guid customerId) =>
        Error.NotFound("Customers.NotFound", $"مشتری با شناسه {customerId} یافت نشد.");

    public static Error NationalCodeAlreadyExists(string nationalCode) =>
        Error.Conflict("Customers.NationalCodeAlreadyExists", $"کد ملی '{nationalCode}' قبلا توسط مشتری دیگری استفاده شده است.");

    public static Error CodeAlreadyExists(string code) =>
        Error.Conflict("Customers.CodeAlreadyExists", $"کد '{code}' قبلا توسط مشتری دیگری استفاده شده است.");

    public static readonly Error NegativeCreditLimit =
        Error.Problem("Customers.NegativeCreditLimit", "سقف اعتبار نمی تواند منفی باشد.");

    public static readonly Error CreditLimitBelowUsed =
        Error.Problem("Customers.CreditLimitBelowUsed", "سقف اعتبار نمی تواند کمتر از اعتبار استفاده شده باشد.");

    public static readonly Error InsufficientCredit =
        Error.Problem("Customers.InsufficientCredit", "اعتبار مشتری کافی نیست.");

    public static readonly Error ReleasedAmountExceedsUsed =
        Error.Problem("Customers.ReleasedAmountExceedsUsed", "مبلغ آزاد شده از اعتبار استفاده شده بیشتر است.");

    public static readonly Error InvalidCreditMutation =
        Error.Problem("Customers.InvalidCreditMutation", "نوع تغییر اعتبار پشتیبانی نمی شود.");

    public static readonly Error AdjustmentDescriptionRequired =
        Error.Problem("Customers.AdjustmentDescriptionRequired", "برای تعدیل اعتبار، وارد کردن توضیحات الزامی است.");

    public static readonly Error CreditMutationAmountMustBePositive =
        Error.Problem("Customers.CreditMutationAmountMustBePositive", "مبلغ تغییر اعتبار باید مثبت باشد.");

    public static readonly Error CreditBalanceUnchanged =
        Error.Problem("Customers.CreditBalanceUnchanged", "موجودی جدید اعتبار با موجودی فعلی برابر است.");

    public static readonly Error IdempotencyKeyRequired =
        Error.Problem("Customers.IdempotencyKeyRequired", "کلید یکتای درخواست (Idempotency Key) الزامی است.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Customers.IdempotencyConflict", "کلید یکتای درخواست متعلق به محتوای دیگری است.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Customers.ConcurrencyConflict", "مشتری از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Customers.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error InvalidCategories =
        Error.Problem("Customers.InvalidCategories", "یک یا چند دسته مشتری معتبر نیستند.");

    public static readonly Error CategoryAlreadyAssigned =
        Error.Conflict("Customers.CategoryAlreadyAssigned", "این دسته بندی قبلا به مشتری اختصاص داده شده است.");

    public static readonly Error CategoryNotAssigned =
        Error.NotFound("Customers.CategoryNotAssigned", "این دسته بندی به مشتری اختصاص داده نشده است.");

    public static Error StoreAccessGrantNotFound(Guid grantId) =>
        Error.NotFound(
            "Customers.StoreAccessGrantNotFound",
            $"مجوز دسترسی به فروشگاه با شناسه {grantId} یافت نشد.");

    public static Error MembershipNotFound(Guid membershipId) =>
        Error.NotFound(
            "Customers.MembershipNotFound",
            $"عضویت مشتری با شناسه {membershipId} یافت نشد.");

    public static readonly Error CreditIdempotencyConflict =
        Error.Conflict("Customers.CreditIdempotencyConflict", "کلید یکتای درخواست متعلق به مشتری دیگری است.");

    public static readonly Error InvalidCursor =
        Error.Problem("Customers.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error CodeImmutable =
        Error.Problem("Customers.CodeImmutable", "کد مشتری پس از ایجاد قابل تغییر نیست.");

    public static readonly Error NotDeleted =
        Error.Problem("Customers.NotDeleted", "مشتری بایگانی نشده است.");

    public static readonly Error AlreadyDeleted =
        Error.Conflict("Customers.AlreadyDeleted", "مشتری قبلا بایگانی شده است.");

    public static readonly Error InvalidPaymentMethods =
        Error.Problem("Customers.InvalidPaymentMethods", "یک یا چند روش پرداخت نامعتبر یا غیرفعال هستند.");

    public static readonly Error InvalidDeliveryMethods =
        Error.Problem("Customers.InvalidDeliveryMethods", "یک یا چند روش تحویل نامعتبر یا غیرفعال هستند.");

    public static readonly Error OrderingMethodsUnavailable =
        Error.Failure("Customers.OrderingMethodsUnavailable", "روش های سفارش قابل اعتبارسنجی نبودند.");

    public static readonly Error OrderableBranchAmbiguous =
        Error.Problem(
            "Customers.OrderableBranchAmbiguous",
            "برای یک تامین کننده بیش از یک شعبه به این فروشگاه متصل است.");

    public static readonly Error EmptySelection =
        Error.Problem("Customers.EmptySelection", "حداقل یک مشتری را انتخاب کنید.");

    public static readonly Error IdRequired =
        Error.Problem("Customers.IdRequired", "شناسه مشتری الزامی است.");

    public static readonly Error CodeRequired =
        Error.Problem("Customers.CodeRequired", "کد مشتری الزامی است.");

    public static readonly Error InvalidSortField =
        Error.Problem("Customers.InvalidSortField", "فیلد مرتب سازی مشتری نامعتبر است.");

    public static readonly Error InvalidSortDirection =
        Error.Problem("Customers.InvalidSortDirection", "جهت مرتب سازی باید صعودی یا نزولی باشد.");
}