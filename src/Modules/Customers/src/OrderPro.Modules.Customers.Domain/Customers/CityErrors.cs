using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CityErrors
{
    public static Error NotFound(int cityId) =>
        Error.NotFound("Cities.NotFound", $"The city with the identifier {cityId} was not found");
}
