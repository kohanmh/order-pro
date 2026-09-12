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

    public static Result<Customer> Create(
        string name,
        string code,
        string firstName,
        string lastName,
        string nationalCode,
        string economicCode,
        string registrationNumber,
        string phone,
        string address,
        string postalCode,
        decimal creditLimit,
        DateTime now)
    {
        var customer = new Customer()
        {
            Id = Guid.NewGuid(),
            Code = code,
            Name = name,
            FirstName = firstName,
            LastName = lastName,
            NationalCode = nationalCode,
            EconomicCode = economicCode,
            RegistrationNumber = registrationNumber,
            Phone = phone,
            Address = address,
            PostalCode = postalCode,
            CreditLimit = creditLimit,
            CurrentCredit = 0,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        customer.Raise(new CustomerCreatedDomainEvent(customer.Id));

        return customer;
    }
    public Result Update(
        string code,
        string name,
        string firstName,
        string lastName,
        string nationalCode,
        string economicCode,
        string registrationNumber,
        string phone,
        string address,
        string postalCode,
        decimal creditLimit, DateTime updatedAt)
    {
        Code = code.Trim();
        Name = name.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        NationalCode = nationalCode.Trim();
        EconomicCode = economicCode?.Trim() ?? string.Empty;
        RegistrationNumber = registrationNumber?.Trim() ?? string.Empty;
        Phone = phone.Trim();
        Address = address?.Trim() ?? string.Empty;
        PostalCode = postalCode?.Trim() ?? string.Empty;
        CreditLimit = creditLimit;
        UpdatedAt = updatedAt;

        return Result.Success();
    }
    public void SetActive(bool isActive, DateTime updatedAt)
    {
        IsActive = isActive;
        UpdatedAt = updatedAt;
    }
}
