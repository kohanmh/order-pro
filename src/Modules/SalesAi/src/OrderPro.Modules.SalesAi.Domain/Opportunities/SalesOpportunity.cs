using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Opportunities;

public sealed class SalesOpportunity : AggregateRoot<Guid>
{
    private SalesOpportunity() { }

    private SalesOpportunity(Guid id) : base(id)
    {
    }

    public Guid CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? ProductId { get; private set; }
    public OpportunityType OpportunityType { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public decimal Score { get; private set; }
    public OpportunityStatus Status { get; private set; }
    public string MetadataJson { get; private set; } = "{}";
    public DateTime DetectedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<SalesOpportunity> Open(
        Guid customerId,
        Guid? productId,
        string title,
        decimal score,
        DateTime now,
        Guid? storeId = null,
        Guid? userId = null,
        OpportunityType type = OpportunityType.CrossSell,
        string? reason = null,
        string? metadataJson = null,
        DateTime? expiresAtUtc = null,
        string? source = null)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (customerId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure<SalesOpportunity>(SalesAiErrors.Invalid);
        }

        return new SalesOpportunity(Guid.NewGuid())
        {
            CustomerId = customerId,
            StoreId = SalesAiText.EmptyToNull(storeId),
            UserId = SalesAiText.EmptyToNull(userId),
            ProductId = SalesAiText.EmptyToNull(productId),
            OpportunityType = type,
            Title = normalized,
            Reason = SalesAiText.Trim(reason, 4000),
            Score = score,
            Status = OpportunityStatus.Open,
            MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : metadataJson.Trim(),
            DetectedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc,
            Source = SalesAiText.Trim(source, 64),
            CreatedAtUtc = now
        };
    }

    public Result Update(
        Guid customerId,
        Guid? productId,
        string title,
        decimal score,
        Guid? storeId,
        Guid? userId,
        OpportunityType type,
        string? reason,
        string? metadataJson,
        DateTime? expiresAtUtc,
        string? source)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (customerId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        CustomerId = customerId;
        StoreId = SalesAiText.EmptyToNull(storeId);
        UserId = SalesAiText.EmptyToNull(userId);
        ProductId = SalesAiText.EmptyToNull(productId);
        OpportunityType = type;
        Title = normalized;
        Reason = SalesAiText.Trim(reason, 4000);
        Score = score;
        MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : metadataJson.Trim();
        ExpiresAtUtc = expiresAtUtc;
        Source = SalesAiText.Trim(source, 64);
        return Result.Success();
    }

    public Result Accept() => Move(OpportunityStatus.Accepted);

    public Result Dismiss() => Move(OpportunityStatus.Dismissed);

    public Result Expire() => Move(OpportunityStatus.Expired);

    private Result Move(OpportunityStatus status)
    {
        if (Status != OpportunityStatus.Open)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        return Result.Success();
    }
}
