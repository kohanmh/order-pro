namespace OrderPro.Modules.Customers.Domain.Provinces;

public static class ProvinceErrors
{
    public static Error NotFound(int provinceId) =>
        Error.NotFound("Provinces.NotFound", $"استان با شناسه {provinceId} یافت نشد.");

    public static Error HasAssociatedCities(int provinceId) =>
        Error.Conflict("Provinces.HasAssociatedCities", $"استان با شناسه {provinceId} به دلیل داشتن شهرهای مرتبط قابل حذف نیست.");

    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Provinces.NameAlreadyExists", $"نام استان '{name}' از قبل توسط استان دیگری استفاده شده است.");

    public static Error CodeAlreadyExists(string code) =>
       Error.Conflict("Provinces.CodeAlreadyExists", $"کد استان '{code}' از قبل توسط استان دیگری استفاده شده است.");
}
