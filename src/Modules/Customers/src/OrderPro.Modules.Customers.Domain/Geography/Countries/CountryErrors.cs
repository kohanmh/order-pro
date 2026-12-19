namespace OrderPro.Modules.Customers.Domain.Countries;

public static class CountryErrors
{
    public static Error NotFound(int countryId) =>
        Error.NotFound("Countries.NotFound", $"کشور با شناسه {countryId} یافت نشد.");

    public static Error HasAssociatedProvinces(int countryId) =>
        Error.Conflict("Countries.HasAssociatedProvinces", $"کشور با شناسه {countryId} به دلیل داشتن استان های مرتبط قابل حذف نیست.");

    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Countries.NameAlreadyExists", $"نام کشور '{name}' قبلا توسط کشور دیگری استفاده شده است.");

    public static Error CodeAlreadyExists(string code) =>
        Error.Conflict("Countries.CodeAlreadyExists", $"کد کشور '{code}' قبلا توسط کشور دیگری استفاده شده است.");
}