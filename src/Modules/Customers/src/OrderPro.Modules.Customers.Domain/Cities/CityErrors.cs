using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Cities;

public static class CityErrors
{
    public static Error NotFound(int cityId) =>
        Error.NotFound("Cities.NotFound", $"The city with the identifier {cityId} was not found");
    public static Error NameAlreadyExists(string name) =>
        Error.Conflict("Cities.NameAlreadyExists", $"The city name '{name}' is already in use by another city");
}
