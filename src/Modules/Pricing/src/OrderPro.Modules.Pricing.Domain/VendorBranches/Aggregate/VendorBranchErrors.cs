namespace OrderPro.Modules.Pricing.Domain.VendorBranches;

public static class VendorBranchErrors
{
    public static Error NotFound(Guid branchId) =>
        Error.NotFound("VendorBranches.NotFound", $"شعبه تامین کننده با شناسه {branchId} یافت نشد.");

    public static readonly Error VendorRequired =
        Error.Problem("VendorBranches.VendorRequired", "شناسه تامین کننده الزامی است.");

    public static readonly Error VendorChangeNotAllowed =
        Error.Conflict("VendorBranches.VendorChangeNotAllowed", "مالک شعبه تامین کننده قابل تغییر نیست.");

    public static readonly Error CodeAlreadyExists =
        Error.Conflict("VendorBranches.CodeAlreadyExists", "کد شعبه برای این تامین کننده از قبل وجود دارد.");

    public static readonly Error RestrictionIdentifiersRequired =
        Error.Problem("VendorBranches.RestrictionIdentifiersRequired", "شناسه های محدودیت روش شعبه الزامی هستند.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("VendorBranches.ConcurrencyConflict", "شعبه تامین کننده از زمان بارگذاری تغییر کرده است.");

    public static readonly Error InvalidCursor =
        Error.Problem("VendorBranches.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");
}
