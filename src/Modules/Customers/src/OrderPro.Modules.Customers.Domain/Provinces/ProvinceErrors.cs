using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Provinces;

public static class ProvinceErrors
{
    public static Error NotFound(int provinceId) =>
        Error.NotFound("Provinces.NotFound", $"The province with the identifier {provinceId} was not found");
    public static Error HasAssociatedCities(int provinceId) =>
            Error.Conflict("Provinces.HasAssociatedCities", $"The province with the identifier {provinceId} cannot be deleted because it has associated cities");

}
