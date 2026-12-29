namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductErrors
{
    public static Error NotFound(Guid productId) =>
        Error.NotFound("Products.NotFound", $"محصول با شناسه {productId} یافت نشد.");

    public static Error AlreadyExists(Guid productId) =>
        Error.Conflict(
            "Products.AlreadyExists",
            $"محصول با شناسه {productId} از قبل وجود دارد.");

    public static readonly Error InvalidMinimumQuantity =
        Error.Problem("Products.InvalidMinimumQuantity", "حداقل تعداد سفارش باید حداقل 1 باشد.");

    public static readonly Error InvalidMaximumQuantity =
        Error.Problem("Products.InvalidMaximumQuantity", "حداکثر تعداد سفارش نمی تواند منفی باشد.");

    public static readonly Error InvalidPackSize =
        Error.Problem("Products.InvalidPackSize", "تعداد در بسته باید حداقل 1 باشد.");

    public static readonly Error InvalidCursor =
        Error.Problem("Products.InvalidCursor", "مقدار نشانگر (Cursor) نامعتبر است.");

    public static readonly Error InvalidPiecesPerCarton =
        Error.Problem("Products.InvalidPiecesPerCarton", "تعداد در کارتن نمی تواند منفی باشد.");

    public static readonly Error InvalidBasePrice =
        Error.Problem("Products.InvalidBasePrice", "قیمت پایه نمی تواند منفی باشد.");

    public static readonly Error BasePriceTooLarge =
        Error.Problem("Products.BasePriceTooLarge", "قیمت پایه نمی تواند بیش از ۹,۹۹۹,۹۹۹,۹۹۹,۹۹۹.۹۹ باشد.");

    public static readonly Error MaximumBelowMinimum =
        Error.Problem("Products.MaximumBelowMinimum", "حداکثر تعداد سفارش نمی تواند کمتر از حداقل تعداد باشد.");

    public static readonly Error NoPackMultipleInRange =
        Error.Problem("Products.NoPackMultipleInRange", "هیچ مضربی از بسته در محدوده سفارش تنظیم شده وجود ندارد.");

    public static readonly Error ActiveProductRequiresCategory =
        Error.Problem("Products.ActiveProductRequiresCategory", "یک محصول فعال نیازمند حداقل یک دسته بندی است.");

    public static readonly Error UnsupportedMaintenanceAction =
        Error.Problem("Products.UnsupportedMaintenanceAction", "عملیات نگهداری دسته بندی پشتیبانی نمی شود.");

    public static readonly Error AssignCategoryRequired =
        Error.Problem("Products.AssignCategoryRequired", "عملیات تخصیص نیازمند یک دسته بندی است.");

    public static readonly Error AssignAndDeactivateExclusive =
        Error.Problem("Products.AssignAndDeactivateExclusive", "تخصیص و غیرفعال سازی با هم قابل انجام نیستند.");

    public static readonly Error SlugAlreadyExists =
        Error.Conflict("Products.SlugAlreadyExists", "شناسه یکتای (Slug) محصول از قبل وجود دارد.");

    public static readonly Error SkuAlreadyExists =
        Error.Conflict("Products.SkuAlreadyExists", "کد کالای (SKU) محصول از قبل وجود دارد.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Products.ConcurrencyConflict", "محصول از زمان بارگذاری تغییر کرده است. لطفا صفحه را به روزرسانی کنید.");

    public static readonly Error InvalidRowVersion =
        Error.Problem("Products.InvalidRowVersion", "نسخه داده ارسال شده نامعتبر است.");

    public static readonly Error VendorChangeNotAllowed =
        Error.Conflict("Products.VendorChangeNotAllowed", "تامین کننده محصول قابل تغییر نیست.");

    public static readonly Error InvalidVendorId =
        Error.Problem("Products.InvalidVendorId", "شناسه تامین کننده محصول نمی تواند خالی باشد.");

    public static readonly Error VendorRequired =
        Error.Problem("Products.VendorRequired", "تامین کننده محصول الزامی است.");

    public static readonly Error VendorUnavailable =
        Error.Problem("Products.VendorUnavailable", "تامین کننده محصول وجود ندارد یا غیرفعال است.");

    public static readonly Error InvalidUnit =
        Error.Problem("Products.InvalidUnit", "واحد محصول نامعتبر است.");

    public static readonly Error InvalidSortField =
        Error.Problem("Products.InvalidSortField", "فیلد مرتب سازی محصول نامعتبر است.");

    public static readonly Error InvalidSortDirection =
        Error.Problem("Products.InvalidSortDirection", "جهت مرتب سازی باید صعودی یا نزولی باشد.");

    public static readonly Error InvalidProductIds =
        Error.Problem("Products.InvalidProductIds", "لیست شناسه محصولات نامعتبر است.");

    public static readonly Error InvalidProductId =
        Error.Problem("Products.InvalidProductId", "شناسه محصول الزامی است.");

    public static readonly Error BarcodeRequired =
        Error.Problem("Products.BarcodeRequired", "بارکد الزامی است.");

    public static readonly Error BarcodeNotFound =
        Error.NotFound("Products.NotFound", "محصولی با این بارکد یافت نشد.");

    public static readonly Error Inactive =
        Error.NotFound("Products.Inactive", "محصولی با این بارکد غیرفعال است.");

    public static readonly Error CategoryNotPermitted =
        Error.Problem("Products.CategoryNotPermitted", "کاربر مجاز به سفارش این دسته بندی محصول نیست.");

    public static readonly Error CategoryAccessUnavailable =
        Error.Problem("Products.CategoryAccessUnavailable", "دسترسی به دسته بندی محصول بارگذاری نشد.");

    public static readonly Error MaintenanceSnapshotChanged =
        Error.Conflict("Products.MaintenanceSnapshotChanged", "اطلاعات ثبت شده نگهداری دسته بندی محصول تغییر کرده است.");

    public static readonly Error AssignCategoryNotFound =
        Error.NotFound("Products.AssignCategoryNotFound", "دسته بندی تخصیص یافته یافت نشد.");

    public static Error ImportRejected(string report) =>
        Error.Problem("Products.ImportRejected", report);

    public static readonly Error EmptySelection =
        Error.Problem("Products.EmptySelection", "حداقل یک محصول انتخاب کنید.");

    public static readonly Error CategoryMembershipEmptySelection =
        Error.Problem("Products.CategoryMembershipEmptySelection", "حداقل یک دسته بندی محصول انتخاب کنید.");

    public static readonly Error CategoryMembershipIdRequired =
        Error.Problem("Products.CategoryMembershipIdRequired", "شناسه دسته بندی محصول الزامی است.");

    public static readonly Error CategoryMembershipProductRequired =
        Error.Problem("Products.CategoryMembershipProductRequired", "شناسه محصول الزامی است.");

    public static readonly Error CategoryMembershipCategoryRequired =
        Error.Problem("Products.CategoryMembershipCategoryRequired", "شناسه دسته بندی الزامی است.");

    public static readonly Error CategoryMembershipAlreadyExists =
        Error.Conflict("Products.CategoryMembershipAlreadyExists", "پیوند دسته بندی محصول از قبل وجود دارد.");

    public static readonly Error CategoryMembershipProductNotFound =
        Error.NotFound("Products.CategoryMembershipProductNotFound", "محصول برای پیوند دسته بندی یافت نشد.");

    public static readonly Error CategoryMembershipCategoryNotFound =
        Error.NotFound("Products.CategoryMembershipCategoryNotFound", "دسته بندی برای پیوند محصول یافت نشد.");

    public static readonly Error ContextRequired =
        Error.Problem("Products.ContextRequired", "برای جزئیات محصول در فروشگاه، شناسه مشتری و شناسه فروشگاه الزامی هستند.");

    public static Error CustomerNotFound(Guid customerId) =>
        Error.NotFound("Products.CustomerNotFound", $"مشتری با شناسه {customerId} یافت نشد.");

    public static readonly Error StoreNotAllowed =
        Error.Problem("Products.StoreNotAllowed", "فروشگاه به عنوان یک فروشگاه فعال برای این مشتری ثبت نشده است.");

    public static readonly Error StoreUnavailable =
        Error.Problem("Products.StoreUnavailable", "برای کاتالوگ فروشگاه، وجود یک فروشگاه فعال برای مشتری الزامی است.");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Products.AudienceUnavailable", "مخاطب محصول قابل تعیین نیست.");

    public static readonly Error VendorCatalogUnavailable =
        Error.Problem("Products.VendorCatalogUnavailable", "کاتالوگ محصولات تامین کننده قابل تعیین نیست.");

    public static readonly Error SupplyScopeUnavailable =
        Error.Problem("Products.SupplyScopeUnavailable", "محدوده عرضه فروشگاه قابل تعیین نیست. دوباره تلاش کنید.");

    public static readonly Error StorefrontStockUnavailable =
        Error.Problem("Products.StorefrontStockUnavailable", "موجودی قابل نمایش فروشگاه در دسترس نیست. دوباره تلاش کنید.");

    public static readonly Error VisitorSalesScopeUnavailable =
        Error.Problem("Products.VisitorSalesScopeUnavailable", "محدودیت های فروش ویزیتور قابل تعیین نیستند.");
}
