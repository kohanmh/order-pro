namespace OrderPro.Modules.Customers.Domain.StoreCategories;

public static class StoreCategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
            Error.NotFound("StoreCategories.NotFound", $"دسته بندی فروشگاه با شناسه {categoryId} یافت نشد.");

    public static Error NameIsRequired =>
        Error.Problem("StoreCategories.NameIsRequired", "نام دسته بندی الزامی است.");

    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("StoreCategories.NameAlreadyExists", $"نام دسته بندی '{name}' قبلا استفاده شده است.");

    public static Error InvalidDiscountPercent =>
        Error.Problem("StoreCategories.InvalidDiscountPercent", "درصد تخفیف باید بین 0 و 100 باشد.");

    public static Error InvalidSortOrder =>
        Error.Problem("StoreCategories.InvalidSortOrder", "ترتیب نمایش باید صفر یا عددی مثبت باشد.");

    public static Error DefaultCategoryAlreadyExists =>
        Error.Conflict("StoreCategories.DefaultCategoryAlreadyExists", "یک دسته بندی پیش فرض از قبل وجود دارد. لطفا ابتدا دسته بندی پیش فرض فعلی را حذف کنید.");

    public static readonly Error InvalidCursor =
        Error.Problem("StoreCategories.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");
}
