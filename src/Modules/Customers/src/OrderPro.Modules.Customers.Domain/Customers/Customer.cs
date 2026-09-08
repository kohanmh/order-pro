using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers.Events;

namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Customer : Entity
{
    private Customer() { }

    public Guid Id { get; private set; }
    public string Code { get; private set; }
    public string Name { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string NationalCode { get; private set; }
    public string EconomicCode { get; private set; }
    public string RegistrationNumber { get; private set; }
    public string Phone { get; private set; }
    public string Address { get; private set; }
    public string PostalCode { get; private set; }
    public decimal CreditLimit { get; private set; }
    public decimal CurrentCredit { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Result<Customer> Create(string name, string firstName, string lastName)
    {
        var customer = new Customer()
        {
            Id = Guid.NewGuid(),
            Code = "123",
            Name = name,
            FirstName = firstName,
            LastName = lastName,
            NationalCode = "123",
            EconomicCode = "123",
            RegistrationNumber = "123",
            Phone = "09120000000",
            Address = "Tehran",
            PostalCode = "111111111",
            CreditLimit = 0,
            CurrentCredit = 0,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        customer.Raise(new CustomerCreatedDomainEvent(customer.Id));
        return customer;
    }
}
