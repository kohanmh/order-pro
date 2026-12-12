namespace OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;

public static class ProofErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Proofs.IdentifiersRequired", "شناسه های کار حذف الزامی هستند.");

    public static readonly Error InvalidStoredName =
        Error.Problem("Proofs.InvalidStoredName", "نام شیء ذخیره شده مدرک نامعتبر است.");

    public static readonly Error JobBusy =
        Error.Problem("Proofs.JobBusy", "کار حذف مدارک در حال اجراست.");

    public static readonly Error LeaseLost =
        Error.Problem("Proofs.LeaseLost", "مجوز اجاره (Lease) کار حذف مدارک از دست رفت.");

    public static readonly Error ContentTypeInvalid =
        Error.Problem("Proofs.ContentTypeInvalid", "نوع محتوای مدرک نامعتبر است.");

    public static readonly Error SizeInvalid =
        Error.Problem("Proofs.SizeInvalid", "حجم مدرک نامعتبر است.");

    public static readonly Error ContentInvalid =
        Error.Problem("Proofs.ContentInvalid", "محتوای مدرک نامعتبر است.");

    public static readonly Error StoreUnavailable =
        Error.NotFound("Proofs.StoreUnavailable", "فضای ذخیره سازی مدارک پیکربندی نشده است.");

    public static readonly Error NotFound =
        Error.NotFound("Proofs.NotFound", "شیء مدرک یافت نشد.");
}