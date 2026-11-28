using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.Events;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.UnitTests;

internal static class CustomerFactory
{
    public static Customer Create(string name = "Test", decimal creditLimit = 1000m, DateTime? now = null)
    {
        Result<Customer> result = Customer.Create(
            name,
            "CUS-TEST",
            "First",
            "Last",
            "001",
            "ECO",
            "REG",
            "021",
            "Address",
            "12345",
            creditLimit,
            "external-customer",
            "active",
            null,
            now ?? DateTime.UtcNow);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    public static Customer WithUsedCredit(decimal used, decimal limit, DateTime now)
    {
        Customer customer = Create("Strict credit", limit, now);
        if (used > 0)
        {
            Result<CustomerCreditLedger> seed = customer.ApplyCreditMutation(
                CreditChangeType.Consume,
                used,
                null,
                null,
                null,
                "seed",
                now);
            Assert.True(seed.IsSuccess);
        }

        return customer;
    }

    public static int CreditEventCount(Customer customer) =>
        customer.DomainEvents().Count(x => x is CustomerCreditChangedDomainEvent);
}
