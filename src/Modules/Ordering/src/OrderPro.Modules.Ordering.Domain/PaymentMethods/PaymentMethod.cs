using OrderPro.Modules.Ordering.Domain.Methods;

namespace OrderPro.Modules.Ordering.Domain.PaymentMethods;

public sealed class PaymentMethod : AggregateRoot<Guid>
{
    private PaymentMethod()
    {
    }

    private PaymentMethod(Guid id, DateTime createdAtUtc)
        : base(id)
    {
        CreatedAtUtc = createdAtUtc;
    }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; }
    public bool UsesCustomerCredit { get; private set; }
    public bool UsesWallet { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<PaymentMethod> Create(
        string code,
        string name,
        string? description,
        int sortOrder,
        bool isDefault,
        bool isActive,
        bool usesCustomerCredit,
        bool usesWallet,
        DateTime now)
    {
        var method = new PaymentMethod(Guid.NewGuid(), now);

        string normalizedCode = code.Trim().ToLowerInvariant();
        Result codeResult = MethodRules.ValidateCode(normalizedCode);
        if (codeResult.IsFailure)
        {
            return Result.Failure<PaymentMethod>(codeResult.Error);
        }

        method.Code = normalizedCode;
        Result configured = method.Configure(name, description, sortOrder, isDefault, isActive, now);
        if (configured.IsFailure)
        {
            return Result.Failure<PaymentMethod>(configured.Error);
        }

        Result funding = method.ConfigureFunding(usesCustomerCredit, usesWallet);
        return funding.IsFailure ? Result.Failure<PaymentMethod>(funding.Error) : method;
    }

    public Result Configure(string name, string? description, int sortOrder, bool isDefault, bool isActive, DateTime now)
    {
        string trimmedName = (name ?? string.Empty).Trim();
        Result validation = MethodRules.ValidateConfiguration(trimmedName, sortOrder, isDefault, isActive);
        if (validation.IsFailure)
        {
            return validation;
        }

        Name = trimmedName;
        Description = (description ?? string.Empty).Trim();
        SortOrder = sortOrder;
        IsDefault = isDefault;
        IsActive = isActive;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result ConfigureFunding(bool credit, bool wallet)
    {
        if (credit && wallet)
        {
            return Result.Failure(MethodErrors.FundingConflict);
        }

        UsesCustomerCredit = credit;
        UsesWallet = wallet;
        return Result.Success();
    }

    public Result Archive(DateTime now)
    {
        if (IsDefault)
        {
            return Result.Failure(MethodErrors.DefaultCannotArchive);
        }

        IsActive = false;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
