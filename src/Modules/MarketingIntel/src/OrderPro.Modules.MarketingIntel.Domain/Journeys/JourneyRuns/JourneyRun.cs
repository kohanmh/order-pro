using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Journeys;

public sealed class JourneyRun : AggregateRoot<Guid>
{
    private JourneyRun()
    {
    }

    private JourneyRun(Guid id) : base(id)
    {
    }

    public Guid JourneyId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public JourneyRunStatus Status { get; private set; }
    public string Step { get; private set; } = "start";
    public DateTime? WaitUntilUtc { get; private set; }
    public string ContextJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<JourneyRun> Start(
        Guid journeyId,
        Guid userId,
        DateTime now,
        Guid? customerId = null,
        string? contextJson = null,
        DateTime? waitUntilUtc = null)
    {
        if (journeyId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<JourneyRun>(MarketingIntelErrors.Invalid);
        }

        return new JourneyRun(Guid.NewGuid())
        {
            JourneyId = journeyId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Status = JourneyRunStatus.Active,
            Step = "start",
            WaitUntilUtc = waitUntilUtc,
            ContextJson = string.IsNullOrWhiteSpace(contextJson) ? "{}" : CustomerEvent.Trim(contextJson, 4000),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(string? step, DateTime? waitUntilUtc, string? contextJson, Guid? customerId, DateTime now)
    {
        Step = CustomerEvent.Trim(step, 64);
        if (string.IsNullOrWhiteSpace(Step))
        {
            Step = "start";
        }

        WaitUntilUtc = waitUntilUtc;
        ContextJson = string.IsNullOrWhiteSpace(contextJson) ? "{}" : CustomerEvent.Trim(contextJson, 4000);
        CustomerId = CustomerEvent.EmptyToNull(customerId);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Advance(string? step, DateTime now)
    {
        if (Status is not (JourneyRunStatus.Active or JourneyRunStatus.Waiting))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Step = CustomerEvent.Trim(step, 64);
        if (string.IsNullOrWhiteSpace(Step))
        {
            Step = "start";
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Complete(DateTime now) => Finish(JourneyRunStatus.Completed, now);

    public Result Cancel(DateTime now) => Finish(JourneyRunStatus.Cancelled, now);

    private Result Finish(JourneyRunStatus status, DateTime now)
    {
        if (Status is not (JourneyRunStatus.Active or JourneyRunStatus.Waiting))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = status;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
