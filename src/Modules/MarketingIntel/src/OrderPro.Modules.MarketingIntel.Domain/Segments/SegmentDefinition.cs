using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Segments;

public sealed class SegmentDefinition
{
    private SegmentDefinition()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid? OwnerId { get; private set; }
    public int Version { get; private set; }
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<SegmentDefinition> Create(string name, string? ruleJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SegmentDefinition>(MarketingIntelErrors.Invalid);
        }

        return new SegmentDefinition
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            Description = string.Empty,
            Version = 1,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(string name, string? ruleJson)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim();
        Version += 1;
        return Result.Success();
    }
}
