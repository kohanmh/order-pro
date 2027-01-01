using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public sealed class CampaignExecution : AggregateRoot<Guid>
{
    private CampaignExecution()
    {
    }

    private CampaignExecution(Guid id) : base(id)
    {
    }

    public Guid CampaignId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? AssignmentId { get; private set; }
    public ExecutionStatus Status { get; private set; }
    public string SkipReason { get; private set; } = string.Empty;
    public string DecisionReason { get; private set; } = string.Empty;
    public IntelChannel? Channel { get; private set; }
    public DateTime? SentAtUtc { get; private set; }
    public DateTime? ConvertedAtUtc { get; private set; }
    public Guid? OrderId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static CampaignExecution Pending(Guid campaignId, Guid userId, DateTime now, Guid? customerId = null, Guid? assignmentId = null) =>
        new CampaignExecution(Guid.NewGuid())
        {
            CampaignId = campaignId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            AssignmentId = CustomerEvent.EmptyToNull(assignmentId),
            Status = ExecutionStatus.Pending,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

    public Result Mark(ExecutionStatus status, DateTime now, string? skipReason = null)
    {
        if (Status != ExecutionStatus.Pending)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = status;
        SkipReason = status == ExecutionStatus.Skipped
            ? CustomerEvent.Trim(skipReason, 64)
            : string.Empty;
        if (status == ExecutionStatus.Sent)
        {
            SentAtUtc = now;
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result RecordStockReview(DateTime now, string reason)
    {
        if (Status is not (ExecutionStatus.Pending or ExecutionStatus.Failed))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        DecisionReason = CustomerEvent.Trim(reason, 255);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Convert(DateTime now)
    {
        if (Status != ExecutionStatus.Sent)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = ExecutionStatus.Converted;
        ConvertedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}
