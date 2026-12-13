namespace OrderPro.Modules.Customers.Domain.CustomerCategories;

public static class CustomerCategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
        Error.NotFound("CustomerCategories.NotFound", $"دسته بندی با شناسه {categoryId} یافت نشد.");

    public static Error SlugAlreadyExists(string slug) =>
        Error.Conflict("CustomerCategories.SlugAlreadyExists", $"دسته بندی با شناسه یکتای (Slug) '{slug}' از قبل وجود دارد. لطفا یک شناسه یکتای متفاوت انتخاب کنید.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("CustomerCategories.ConcurrencyConflict", "دسته بندی مشتری از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("CustomerCategories.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");
}
