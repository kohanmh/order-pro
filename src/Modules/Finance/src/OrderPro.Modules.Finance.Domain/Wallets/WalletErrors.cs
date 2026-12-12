namespace OrderPro.Modules.Finance.Domain.Wallets;

public static class WalletErrors
{
    public static readonly Error IdentifiersRequired =
        Error.Problem("Wallets.IdentifiersRequired", "شناسه کیف پول و شناسه مشتری الزامی است.");

    public static readonly Error InvalidBalance =
        Error.Problem("Wallets.InvalidBalance", "موجودی کیف پول نمی تواند منفی باشد.");

    public static readonly Error InvalidAmount =
        Error.Problem("Wallets.InvalidAmount", "مبلغ باید مثبت باشد.");

    public static readonly Error Inactive =
        Error.Problem("Wallets.Inactive", "کیف پول غیرفعال است.");

    public static readonly Error InsufficientBalance =
        Error.Problem("Wallets.InsufficientBalance", "موجودی کیف پول کافی نیست.");

    public static readonly Error InvalidIdempotencyKey =
        Error.Problem("Wallets.InvalidIdempotencyKey", "کلید یکتای درخواست نامعتبر است.");

    public static Error NotFound(Guid id) =>
        Error.NotFound("Wallets.NotFound", $"کیف پولی با شناسه {id} یافت نشد.");

    public static readonly Error WalletNotFound =
        Error.NotFound("Wallets.WalletNotFound", "کیف پول یافت نشد.");

    public static readonly Error AlreadyExists =
        Error.Conflict("Wallets.AlreadyExists", "کیف پول از قبل وجود دارد.");

    public static readonly Error IdempotencyConflict =
        Error.Conflict("Wallets.IdempotencyConflict", "کلید یکتای درخواست متعلق به عملیات دیگری روی کیف پول است.");

    public static readonly Error WriteConflict =
        Error.Conflict("Wallets.WriteConflict", "یک درخواست مالی همزمان شناسایی شد. لطفا دوباره تلاش کنید.");
}
