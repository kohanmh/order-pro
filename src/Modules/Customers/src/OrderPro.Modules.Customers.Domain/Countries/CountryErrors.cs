using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Countries;

public static class CountryErrors
{
    public static Error NotFound(int countryId) =>
        Error.NotFound("Countries.NotFound", $"The country with the identifier {countryId} was not found");

    public static Error HasAssociatedProvinces(int countryId) =>
        Error.Conflict("Countries.HasAssociatedProvinces", $"The country with the identifier {countryId} cannot be deleted because it has associated provinces");
}