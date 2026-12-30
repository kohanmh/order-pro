namespace OrderPro.Modules.Catalog.Domain.Categories;

public static class CategoryErrors
{
    public static Error NotFound(Guid categoryId) =>
        Error.NotFound("Categories.NotFound", $"دسته بندی با شناسه {categoryId} یافت نشد.");

    public static readonly Error SelfParent =
        Error.Problem("Categories.SelfParent", "یک دسته بندی نمی تواند والد خودش باشد.");

    public static readonly Error ParentCycle =
        Error.Problem("Categories.ParentCycle", "دسته بندی والد انتخاب شده باعث ایجاد یک چرخه (Cycle) می شود.");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Categories.SlugAlreadyExists", "شناسه یکتای (Slug) دسته بندی از قبل وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Categories.ConcurrencyConflict", "دسته بندی از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Categories.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error ParentNotFound =
        Error.NotFound("Categories.ParentNotFound", "دسته بندی والد یافت نشد.");

    public static readonly Error WouldOrphanActiveProduct =
        Error.Problem("Categories.WouldOrphanActiveProduct", "آرشیو کردن این دسته بندی باعث بدون دسته شدن یک محصول فعال می شود.");

    public static readonly Error IdRequired =
        Error.Problem("Categories.IdRequired", "شناسه دسته بندی الزامی است.");

    public static readonly Error EmptySelection =
        Error.Problem("Categories.EmptySelection", "حداقل یک دسته بندی را انتخاب کنید.");

    public static readonly Error SlugRequired =
        Error.Problem("Categories.SlugRequired", "شناسه یکتای (Slug) دسته بندی الزامی است.");
}
