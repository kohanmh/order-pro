namespace OrderPro.Modules.Engagement.Domain.PushCampaigns;

public static class CampaignErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Campaigns.IdentifiersRequired", "شناسه های کمپین، مستأجر و کاربر الزامی هستند.");

    public static readonly Error InvalidTitle =
        Error.Problem("Campaigns.InvalidTitle", "عنوان کمپین الزامی است و نباید بیش از ۱۲۰ کاراکتر باشد.");

    public static readonly Error InvalidBody =
        Error.Problem("Campaigns.InvalidBody", "متن کمپین الزامی است و نباید بیش از 1000 کاراکتر باشد.");

    public static readonly Error InvalidTargetPath =
        Error.Problem("Campaigns.InvalidTargetPath", "تنها مسیرهای داخلی برنامه مجاز هستند.");

    public static readonly Error MediaReferenceTooLong =
        Error.Problem("Campaigns.MediaReferenceTooLong", "مرجع فایل رسانه (Media) بسیار طولانی است.");

    public static readonly Error PayloadTooLarge =
        Error.Problem("Campaigns.PayloadTooLarge", "حجم داده ارسالی (Payload) از حد مجاز بایت UTF-8 بیشتر است.");

    public static readonly Error InvalidAudience =
        Error.Problem("Campaigns.InvalidAudience", "انتخاب مخاطب کمپین نامعتبر است.");

    public static readonly Error AudienceLocked =
        Error.Problem("Campaigns.AudienceLocked", "پس از قرار گرفتن در صف، مخاطبین قابل تغییر نیستند.");

    public static readonly Error InvalidAudienceSpecification =
        Error.Problem("Campaigns.InvalidAudienceSpecification", "مشخصات مخاطبین نامعتبر است.");

    public static readonly Error OnlyDraftCanEdit =
        Error.Problem("Campaigns.OnlyDraftCanEdit", "تنها کمپین های پیش نویس (Draft) قابل ویرایش هستند.");

    public static readonly Error OnlyDraftCanDelete =
        Error.Problem("Campaigns.OnlyDraftCanDelete", "تنها کمپین های پیش نویس (Draft) قابل حذف هستند.");

    public static readonly Error OnlyDraftCanQueue =
        Error.Problem("Campaigns.OnlyDraftCanQueue", "تنها کمپین های پیش نویس (Draft) قابل قرارگیری در صف هستند.");

    public static readonly Error NotQueued =
        Error.Problem("Campaigns.NotQueued", "کمپین در صف ارسال قرار ندارد.");

    public static readonly Error InvalidSubscriptionCount =
        Error.Problem("Campaigns.InvalidSubscriptionCount", "تعداد اشتراک نامعتبر است.");

    public static readonly Error NotSending =
        Error.Problem("Campaigns.NotSending", "کمپین در حال ارسال نیست.");

    public static readonly Error InvalidCompletionCounts =
        Error.Problem("Campaigns.InvalidCompletionCounts", "تعدادهای تکمیل شده کمپین نامعتبر هستند.");

    public static readonly Error InvalidReceipt =
        Error.Problem("Campaigns.InvalidReceipt", "رسید کمپین نامعتبر است.");

    public static readonly Error RecipientIdentityRequired =
        Error.Problem("Campaigns.RecipientIdentityRequired", "شناسه گیرنده الزامی است.");

    public static readonly Error LeaseRequired =
        Error.Problem("Campaigns.LeaseRequired", "مالک و مدت زمان اجاره (Lease) الزامی است.");

    public static readonly Error NotClaimable =
        Error.Problem("Campaigns.NotClaimable", "گیرنده قابل تخصیص (Claim) نیست.");

    public static readonly Error LeaseNotOwned =
        Error.Problem("Campaigns.LeaseNotOwned", "اجاره ارسال متعلق به این پردازشگر (Worker) نیست.");

    public static readonly Error MediaTypeRequired =
        Error.Problem("Campaigns.MediaTypeRequired", "نوع رسانه برای فایل انتخاب شده الزامی است.");

    public static readonly Error MediaFileRequired =
        Error.Problem("Campaigns.MediaFileRequired", "فایل رسانه کمپین الزامی است.");

    public static readonly Error InvalidImage =
        Error.Problem("Campaigns.InvalidImage", "تصویر کمپین باید یک فایل JPG، PNG یا WebP معتبر تا حجم ۸ مگابایت باشد.");

    public static readonly Error InvalidAnimation =
        Error.Problem("Campaigns.InvalidAnimation", "انیمیشن کمپین باید یک فایل GIF یا WebP متحرک تا حجم 15 مگابایت باشد.");

    public static readonly Error InvalidVideo =
        Error.Problem("Campaigns.InvalidVideo", "ویدیو کمپین باید یک فایل MP4 یا WebM معتبر تا حجم 50 مگابایت باشد.");

    public static readonly Error InvalidPoster =
        Error.Problem("Campaigns.InvalidPoster", "تصویر کاور ویدیو (Poster) باید یک فایل JPG، PNG یا WebP معتبر تا حجم ۸ مگابایت باشد.");

    public static Error NotFound(Guid campaignId) =>
        Error.NotFound("Campaigns.NotFound", $"کمپین با شناسه {campaignId} یافت نشد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Campaigns.ConcurrencyConflict", "کمپین از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error CategoryValidationFailed =
        Error.Problem("Campaigns.CategoryValidationFailed", "دسته بندی انتخاب شده برای کمپین غیرفعال است یا وجود ندارد.");

    public static readonly Error SegmentRequired =
        Error.Problem("Campaigns.SegmentRequired", "مخاطبان بخش بندی شده (Segment) نیازمند یک شناسه بخش (Segment) معتبر هستند.");

    public static readonly Error OperationConflict =
        Error.Conflict("Campaigns.OperationConflict", "تغییرات کمپین با درخواست دیگری تداخل پیدا کرد.");

    public static Error NotificationNotFound(Guid campaignId) =>
        Error.NotFound("Campaigns.NotificationNotFound", $"اعلان با شناسه {campaignId} یافت نشد.");
}