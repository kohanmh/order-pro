using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Experiments;

public sealed class ExperimentDefinition : AggregateRoot<Guid>
{
    private ExperimentDefinition()
    {
    }

    private ExperimentDefinition(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public Guid? CampaignId { get; private set; }
    public string Hypothesis { get; private set; } = string.Empty;
    public string Status { get; private set; } = "draft";
    public string PrimaryMetric { get; private set; } = string.Empty;
    public string GuardrailMetric { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ExperimentDefinition> Create(string name, string? hypothesis, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<ExperimentDefinition>(MarketingIntelErrors.Invalid);
        }

        return new ExperimentDefinition(Guid.NewGuid())
        {
            Name = normalized,
            Hypothesis = CustomerEvent.Trim(hypothesis, 500),
            Status = "draft",
            PrimaryMetric = string.Empty,
            GuardrailMetric = string.Empty,
            CreatedAtUtc = now
        };
    }

    public Result Transition(string action)
    {
        string next = (action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "start" => "running",
            "stop" => "stopped",
            "complete" => "completed",
            "archive" => "archived",
            _ => string.Empty
        };
        if (next.Length == 0)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = next;
        return Result.Success();
    }

    public Result Update(
        string name,
        string? hypothesis,
        Guid? campaignId = null,
        string? primaryMetric = null,
        string? guardrailMetric = null)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        Hypothesis = CustomerEvent.Trim(hypothesis, 500);
        CampaignId = CustomerEvent.EmptyToNull(campaignId);
        PrimaryMetric = CustomerEvent.Trim(primaryMetric, 80);
        GuardrailMetric = CustomerEvent.Trim(guardrailMetric, 80);
        return Result.Success();
    }
}
