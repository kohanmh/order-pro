using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public sealed class SegmentDefinition : AggregateRoot<Guid>
{
    private SegmentDefinition()
    {
    }

    private SegmentDefinition(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid? OwnerId { get; private set; }
    public int Version { get; private set; }
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<SegmentDefinition> Create(
        string name,
        string? ruleJson,
        DateTime now,
        Guid? ownerId = null,
        int? version = null,
        string? description = null)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SegmentDefinition>(MarketingIntelErrors.Invalid);
        }

        if (version is < 1)
        {
            return Result.Failure<SegmentDefinition>(MarketingIntelErrors.Invalid);
        }

        return new SegmentDefinition(Guid.NewGuid())
        {
            Name = normalized,
            Description = CustomerEvent.Trim(description, 500),
            OwnerId = CustomerEvent.EmptyToNull(ownerId),
            Version = version ?? 1,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(
        string name,
        string? ruleJson,
        DateTime now,
        Guid? ownerId = null,
        int? version = null,
        string? description = null,
        bool? isActive = null)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        if (version is < 1)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        if (description is not null)
        {
            Description = CustomerEvent.Trim(description, 500);
        }

        if (ownerId.HasValue)
        {
            OwnerId = CustomerEvent.EmptyToNull(ownerId);
        }

        RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim();
        Version = version ?? Version + 1;
        if (isActive is bool active)
        {
            IsActive = active;
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }
}
