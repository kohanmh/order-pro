using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Domain.Customers.Events;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Customer : Entity
{
    private readonly List<Store> _stores = [];
    private readonly List<CustomerCategoryMembership> _categoryMemberships = [];
    private readonly List<CustomerMembership> _memberships = [];
    private readonly List<CustomerCreditLedger> _creditLedgers = [];
    private readonly List<StoreAccessGrant> _storeAccessGrants = [];

    private Customer()
    {
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string NationalCode { get; private set; } = null!;
    public string EconomicCode { get; private set; } = null!;
    public string RegistrationNumber { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Address { get; private set; } = null!;
    public string PostalCode { get; private set; } = null!;
    public decimal CreditLimit { get; private set; }
    public decimal CurrentCredit { get; private set; }
    public decimal RemainingCredit => CreditLimit - CurrentCredit;
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<Store> Stores => _stores.AsReadOnly();
    public IReadOnlyCollection<CustomerCategoryMembership> CategoryMemberships => _categoryMemberships.AsReadOnly();
    public IReadOnlyCollection<CustomerMembership> Memberships => _memberships.AsReadOnly();
    public IReadOnlyCollection<CustomerCreditLedger> CreditLedgers => _creditLedgers.AsReadOnly();
    public IReadOnlyCollection<StoreAccessGrant> StoreAccessGrants => _storeAccessGrants.AsReadOnly();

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
        var customer = new Customer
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
        decimal creditLimit,
        DateTime updatedAt)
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
