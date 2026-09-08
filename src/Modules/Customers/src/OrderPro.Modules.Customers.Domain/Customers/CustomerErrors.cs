using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers;

public static class CustomerErrors
{
    public static Error NotFound(Guid customerId) =>
        Error.NotFound("Customers.NotFound", $"The customer with the identifier {customerId} was not found");

    public static readonly Error EndDatePrecedesStartDate = Error.Problem(
        "Customers.EndDatePrecedesStartDate",
        "The customer end date precedes the start date");

    public static readonly Error NoTicketsFound = Error.Problem(
        "Customers.NoTicketsFound",
        "The customer does not have any ticket types defined");

    public static readonly Error NotDraft = Error.Problem("Customers.NotDraft", "The customer is not in draft status");


    public static readonly Error AlreadyCanceled = Error.Problem(
        "Customers.AlreadyCanceled",
        "The customer was already canceled");


    public static readonly Error AlreadyStarted = Error.Problem(
        "Customers.AlreadyStarted",
        "The customer has already started");
}
