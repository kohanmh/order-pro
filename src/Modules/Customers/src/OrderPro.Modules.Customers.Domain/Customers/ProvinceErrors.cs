using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers;

public static class ProvinceErrors
{
    public static Error NotFound(int provinceId) =>
        Error.NotFound("Provinces.NotFound", $"The province with the identifier {provinceId} was not found");
}
