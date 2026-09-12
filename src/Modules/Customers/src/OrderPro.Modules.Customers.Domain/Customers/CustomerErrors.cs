using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CustomerErrors
{
    public static Error NotFound(Guid customerId) =>
        Error.NotFound("Customers.NotFound", $"The customer with the identifier {customerId} was not found");

    public static Error NationalCodeAlreadyExists(string nationalCode) =>
        Error.Conflict(
            "Customers.NationalCodeAlreadyExists",
            $"The national code '{nationalCode}' is already in use by another customer");

    public static Error CodeAlreadyExists(string code) =>
        Error.Conflict(
            "Customers.CodeAlreadyExists",
            $"The code '{code}' is already in use by another customer");
}
