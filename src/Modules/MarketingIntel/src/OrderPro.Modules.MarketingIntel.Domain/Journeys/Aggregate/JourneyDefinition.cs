using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Journeys;

public sealed class JourneyDefinition : AggregateRoot<Guid>
{
    private JourneyDefinition()
    {
    }

    private JourneyDefinition(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string DefinitionJson { get; private set; } = "{}";
    public JourneyTriggerType TriggerType { get; private set; }
    public Guid? LinkedCampaignId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<JourneyDefinition> Create(string name, string? definitionJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<JourneyDefinition>(MarketingIntelErrors.Invalid);
        }

        return new JourneyDefinition(Guid.NewGuid())
        {
            Name = normalized,
            DefinitionJson = string.IsNullOrWhiteSpace(definitionJson) ? "{}" : definitionJson.Trim(),
            TriggerType = JourneyTriggerType.SegmentEnter,
            IsActive = true,
            CreatedAtUtc = now
        };
    }

    public Result Update(string name, string? definitionJson, bool isActive)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        DefinitionJson = string.IsNullOrWhiteSpace(definitionJson) ? "{}" : definitionJson.Trim();
        IsActive = isActive;
        return Result.Success();
    }
}
