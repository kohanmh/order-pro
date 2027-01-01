using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public sealed class ContentDraft : AggregateRoot<Guid>
{
    private ContentDraft()
    {
    }

    private ContentDraft(Guid id) : base(id)
    {
    }

    public Guid CampaignId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string PolicyFlagsJson { get; private set; } = "[]";
    public bool Approved { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ContentDraft> Create(Guid campaignId, string title, string? body, DateTime now, Guid? createdBy = null, string? policyFlagsJson = null)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (campaignId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure<ContentDraft>(MarketingIntelErrors.Invalid);
        }

        return new ContentDraft(Guid.NewGuid())
        {
            CampaignId = campaignId,
            Title = normalized,
            Body = body ?? string.Empty,
            PolicyFlagsJson = string.IsNullOrWhiteSpace(policyFlagsJson) ? "[]" : policyFlagsJson.Trim(),
            CreatedBy = CustomerEvent.EmptyToNull(createdBy),
            CreatedAtUtc = now
        };
    }

    public Result Approve(Guid approverId, DateTime now)
    {
        if (Approved)
        {
            return Result.Success();
        }

        if (approverId == Guid.Empty)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Approved = true;
        ApprovedBy = approverId;
        ApprovedAtUtc = now;
        return Result.Success();
    }

    public Result Update(Guid campaignId, string title, string? body, string? policyFlagsJson = null)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (campaignId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        CampaignId = campaignId;
        Title = normalized;
        Body = body ?? string.Empty;
        PolicyFlagsJson = string.IsNullOrWhiteSpace(policyFlagsJson) ? PolicyFlagsJson : policyFlagsJson.Trim();
        return Result.Success();
    }
}
