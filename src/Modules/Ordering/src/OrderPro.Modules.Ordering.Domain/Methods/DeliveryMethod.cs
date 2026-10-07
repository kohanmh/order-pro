using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Domain.Methods;

public sealed class DeliveryMethod : Entity
{
    private DeliveryMethod()
    {
    }

    public Guid Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public int SortOrder { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static Result<DeliveryMethod> Create(
        string code,
        string name,
        string? description,
        int sortOrder,
        bool isDefault,
        bool isActive,
        DateTime now)
    {
        var method = new DeliveryMethod
        {
            Id = Guid.NewGuid(),
            CreatedAtUtc = now
        };

        string normalizedCode = code.Trim().ToLowerInvariant();
        Result codeResult = MethodRules.ValidateCode(normalizedCode);
        if (codeResult.IsFailure)
        {
            return Result.Failure<DeliveryMethod>(codeResult.Error);
        }

        method.Code = normalizedCode;
        Result configured = method.Configure(name, description, sortOrder, isDefault, isActive, now);
        return configured.IsFailure ? Result.Failure<DeliveryMethod>(configured.Error) : method;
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
