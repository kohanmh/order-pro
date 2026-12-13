namespace OrderPro.Modules.Customers.Domain.Provinces.Cities;

public static class CityErrors
{
    public static Error NotFound(int cityId) =>
        Error.NotFound("Cities.NotFound", $"شهر با شناسه {cityId} یافت نشد.");

    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Cities.NameAlreadyExists", $"نام شهر '{name}' قبلا توسط شهر دیگری استفاده شده است.");
}
