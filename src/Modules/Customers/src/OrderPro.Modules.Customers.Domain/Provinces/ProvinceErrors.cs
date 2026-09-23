using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Provinces;

public static class ProvinceErrors
{
    public static Error NotFound(int provinceId) =>
        Error.NotFound("Provinces.NotFound", $"The province with the identifier {provinceId} was not found");
    public static Error HasAssociatedCities(int provinceId) =>
            Error.Conflict("Provinces.HasAssociatedCities", $"The province with the identifier {provinceId} cannot be deleted because it has associated cities");
    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Provinces.NameAlreadyExists", $"The province name '{name}' is already in use by another province");
    public static Error CodeAlreadyExists(string code) =>
       Error.Conflict("Provinces.CodeAlreadyExists", $"The Province code '{code}' is already in use by another Province");
}
