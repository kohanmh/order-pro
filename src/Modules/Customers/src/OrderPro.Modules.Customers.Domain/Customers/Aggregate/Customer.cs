using OrderPro.Modules.Customers.Domain.Customers.CustomerCategoryMemberships;
using OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Customers.Events;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
namespace OrderPro.Modules.Customers.Domain.Customers;

public sealed class Customer : AggregateRoot<Guid>
{
    private readonly List<Store> _stores = [];
    private readonly List<CustomerCategoryMembership> _categoryMemberships = [];
    private readonly List<CustomerMembership> _memberships = [];
    private readonly List<CustomerCreditLedger> _creditLedgers = [];
    private readonly List<StoreAccessGrant> _storeAccessGrants = [];

    private Customer()
    {
    }

    private Customer(
        Guid id,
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
        string outSourceId,
        string outSourceStatusId,
        int? outSourceCompanyId,
        DateTime now)
        : base(id)
    {
        Code = code;
        Name = name.Trim();
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        NationalCode = nationalCode.Trim();
        EconomicCode = economicCode.Trim();
        RegistrationNumber = registrationNumber.Trim();
        Phone = phone.Trim();
        Address = address.Trim();
        PostalCode = postalCode.Trim();
        CreditLimit = NormalizeCredit(creditLimit);
        CurrentCredit = 0;
        OutSourceID = outSourceId;
        OutSourceStatusID = outSourceStatusId;
        OutSourceCompanyID = outSourceCompanyId;
        IsActive = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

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
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedByUserId { get; private set; }
    public string? DeleteReason { get; private set; }
    public string OutSourceID { get; private set; }
    public string OutSourceStatusID { get; private set; }
    public int? OutSourceCompanyID { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<Store> Stores => _stores.AsReadOnly();
    public IReadOnlyCollection<CustomerCategoryMembership> CategoryMemberships => _categoryMemberships.AsReadOnly();
    public IReadOnlyCollection<CustomerMembership> Memberships => _memberships.AsReadOnly();
    public IReadOnlyCollection<CustomerCreditLedger> CreditLedgers => _creditLedgers.AsReadOnly();
    public IReadOnlyCollection<StoreAccessGrant> StoreAccessGrants => _storeAccessGrants.AsReadOnly();

    public static Result<Customer> Create(
        string name,
        string? code,
        string firstName,
        string lastName,
        string nationalCode,
        string economicCode,
        string registrationNumber,
        string phone,
        string address,
        string postalCode,
        decimal creditLimit,
        string outSourceID,
        string outSourceStatusID,
        int? outSourceCompanyID,
        DateTime now) =>
        Create(
            Guid.NewGuid(),
            name,
            code,
            firstName,
            lastName,
            nationalCode,
            economicCode,
            registrationNumber,
            phone,
            address,
            postalCode,
            creditLimit,
            outSourceID,
            outSourceStatusID,
            outSourceCompanyID,
            now);

    public static Result<Customer> Create(
        Guid id,
        string name,
        string? code,
        string firstName,
        string lastName,
        string nationalCode,
        string economicCode,
        string registrationNumber,
        string phone,
        string address,
        string postalCode,
        decimal creditLimit,
        string outSourceID,
        string outSourceStatusID,
        int? outSourceCompanyID,
        DateTime now)
    {
        if (id == Guid.Empty)
        {
            return Result.Failure<Customer>(CustomerErrors.IdRequired);
        }

        if (creditLimit < 0)
        {
            return Result.Failure<Customer>(CustomerErrors.NegativeCreditLimit);
        }

        string naturalKey = string.IsNullOrWhiteSpace(code)
            ? $"CUS-{Guid.NewGuid():N}"[..16].ToUpperInvariant()
            : code.Trim().ToUpperInvariant();

        var customer = new Customer(
            id,
            naturalKey,
            name,
            firstName,
            lastName,
            nationalCode,
            economicCode,
            registrationNumber,
            phone,
            address,
            postalCode,
            creditLimit,
            outSourceID,
            outSourceStatusID,
            outSourceCompanyID,
            now);

        customer.Raise(new CustomerCreatedDomainEvent(customer.Id));

        return customer;
    }

    public Result UpdateProfile(
        string name,
        string? firstName,
        string? lastName,
        string? nationalCode,
        string? economicCode,
        string? registrationNumber,
        string? phone,
        string? address,
        string? postalCode,
        string outSourceID,
        string outSourceStatusID,
        int? outSourceCompanyID,
        bool isActive,
        DateTime updatedAt)
    {
        Name = name.Trim();
        FirstName = (firstName ?? string.Empty).Trim();
        LastName = (lastName ?? string.Empty).Trim();
        NationalCode = (nationalCode ?? string.Empty).Trim();
        EconomicCode = (economicCode ?? string.Empty).Trim();
        RegistrationNumber = (registrationNumber ?? string.Empty).Trim();
        Phone = (phone ?? string.Empty).Trim();
        if (Address != address)
        { Address = (address ?? string.Empty).Trim(); }
        if (PostalCode != postalCode)
        { PostalCode = (postalCode ?? string.Empty).Trim(); }
        OutSourceID = (outSourceID ?? string.Empty).Trim();
        OutSourceStatusID = (outSourceStatusID ?? string.Empty).Trim();
        OutSourceCompanyID = outSourceCompanyID;
        IsActive = isActive;
        UpdatedAt = updatedAt;

        return Result.Success();
    }

    public void ApplyRegisteredStoreLocation(string address, string postalCode, DateTime now)
    {
        Address = (address ?? string.Empty).Trim();
        PostalCode = (postalCode ?? string.Empty).Trim();
        UpdatedAt = now;
    }

    public Result SetCode(string code)
    {
        string normalized = code.Trim().ToUpperInvariant();
        if (string.Equals(Code, normalized, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        return Result.Failure(CustomerErrors.CodeImmutable);
    }

    public void SetActive(bool isActive, DateTime updatedAt)
    {
        IsActive = isActive;
        UpdatedAt = updatedAt;
    }

    public void Delete(Guid? deletedByUserId, string? reason, DateTime now)
    {
        if (!IsDeleted)
        {
            IsDeleted = true;
            IsActive = false;
            DeletedAt = now;
            DeletedByUserId = deletedByUserId;
            DeleteReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
            UpdatedAt = now;
        }

        foreach (Store store in _stores)
        {
            store.SetActive(false, now);
        }
    }

    public Result Restore(DateTime now)
    {
        if (!IsDeleted)
        {
            return Result.Failure(CustomerErrors.NotDeleted);
        }

        IsDeleted = false;
        DeletedAt = null;
        DeletedByUserId = null;
        DeleteReason = null;
        IsActive = true;
        UpdatedAt = now;
        return Result.Success();
    }

    public Result SetCreditLimit(decimal creditLimit)
    {
        if (creditLimit < 0)
        {
            return Result.Failure(CustomerErrors.NegativeCreditLimit);
        }

        decimal normalized = NormalizeCredit(creditLimit);
        if (normalized < CurrentCredit)
        {
            return Result.Failure(CustomerErrors.CreditLimitBelowUsed);
        }

        CreditLimit = normalized;
        return Result.Success();
    }

    public Result<CustomerCreditLedger> ApplyCreditMutation(
        CreditChangeType changeType,
        decimal value,
        Guid? orderId,
        Guid? createdByUserId,
        string? description,
        string? idempotencyKey,
        DateTime now)
    {
        decimal before = CurrentCredit;
        decimal after;
        decimal amount;
        string normalizedDescription = (description ?? string.Empty).Trim();

        if (changeType == CreditChangeType.Adjust)
        {
            after = NormalizeCredit(value);
            if (string.IsNullOrWhiteSpace(normalizedDescription))
            {
                return Result.Failure<CustomerCreditLedger>(CustomerErrors.AdjustmentDescriptionRequired);
            }

            if (after == before)
            {
                return Result.Failure<CustomerCreditLedger>(CustomerErrors.CreditBalanceUnchanged);
            }

            amount = Math.Abs(after - before);
            normalizedDescription =
                $"{normalizedDescription}\nPrevious used balance: {before:0.00}; new used balance: {after:0.00}";
        }
        else
        {
            amount = NormalizeCredit(value);
            if (amount <= 0)
            {
                return Result.Failure<CustomerCreditLedger>(CustomerErrors.CreditMutationAmountMustBePositive);
            }

            after = changeType switch
            {
                CreditChangeType.Consume => before + amount,
                CreditChangeType.Release => before - amount,
                _ => before
            };

            if (changeType is not CreditChangeType.Consume and not CreditChangeType.Release)
            {
                return Result.Failure<CustomerCreditLedger>(CustomerErrors.InvalidCreditMutation);
            }

            if (string.IsNullOrWhiteSpace(normalizedDescription))
            {
                normalizedDescription = changeType == CreditChangeType.Consume
                    ? "Customer credit consumed"
                    : "Customer credit released";
            }
        }

        if (after < 0)
        {
            return Result.Failure<CustomerCreditLedger>(CustomerErrors.ReleasedAmountExceedsUsed);
        }

        if (after > CreditLimit)
        {
            return Result.Failure<CustomerCreditLedger>(CustomerErrors.InsufficientCredit);
        }

        string key = (idempotencyKey ?? string.Empty).Trim();
        if (key.Length > 160)
        {
            return Result.Failure<CustomerCreditLedger>(CustomerErrors.IdempotencyKeyRequired);
        }

        CurrentCredit = after;
        var ledger = CustomerCreditLedger.Create(
            Id,
            changeType,
            amount,
            before,
            after,
            key,
            orderId,
            normalizedDescription,
            createdByUserId,
            now);

        _creditLedgers.Add(ledger);
        Raise(new CustomerCreditChangedDomainEvent(
            Id,
            changeType.ToString(),
            amount,
            before,
            after,
            orderId));

        return ledger;
    }

    public void ReplaceCategoryMemberships(IReadOnlyList<Guid> categoryIds)
    {
        _categoryMemberships.Clear();
        foreach (Guid categoryId in categoryIds.Where(x => x != Guid.Empty).Distinct())
        {
            _categoryMemberships.Add(CustomerCategoryMembership.Create(Id, categoryId));
        }
    }

    public void GrantMembership(Guid userId)
    {
        if (_memberships.Any(x => x.UserId == userId))
        {
            return;
        }

        _memberships.Add(CustomerMembership.Create(userId, Id));
    }

    public static decimal NormalizeCredit(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.ToEven);

    public override string ToString() => Name;
}
