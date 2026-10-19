using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Briefings;

public sealed class DailySalesBriefing
{
    private DailySalesBriefing()
    {
    }

    public Guid Id { get; private set; }
    public Guid VisitorUserId { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateOnly BriefingDate { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Notes { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public decimal RevenueTarget { get; private set; }
    public decimal? MaxDiscountPercent { get; private set; }
    public string PushBrandsJson { get; private set; } = "[]";
    public string PushProductIdsJson { get; private set; } = "[]";
    public string MandatoryProductIdsJson { get; private set; } = "[]";
    public string PromoOfWeek { get; private set; } = string.Empty;
    public string PriorityCustomerIdsJson { get; private set; } = "[]";
    public string PriorityStoreIdsJson { get; private set; } = "[]";
    public bool IsPublished { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<DailySalesBriefing> Write(Guid visitorUserId, DateOnly briefingDate, string body, DateTime now)
    {
        string text = (body ?? string.Empty).Trim();
        if (visitorUserId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
        }

        string title = text.Split('\n')[0].Trim();
        if (title.Length > 200)
        {
            title = title[..200];
        }

        return new DailySalesBriefing
        {
            Id = Guid.NewGuid(),
            VisitorUserId = visitorUserId,
            CreatedBy = visitorUserId,
            BriefingDate = briefingDate,
            Title = title,
            Notes = text,
            Body = text,
            PushBrandsJson = "[]",
            PushProductIdsJson = "[]",
            MandatoryProductIdsJson = "[]",
            PromoOfWeek = string.Empty,
            PriorityCustomerIdsJson = "[]",
            PriorityStoreIdsJson = "[]",
            IsPublished = false,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public void Replace(string body)
    {
        Body = (body ?? string.Empty).Trim();
        Notes = Body;
        string title = Body.Split('\n')[0].Trim();
        Title = title.Length > 200 ? title[..200] : title;
    }

    public void Publish() => IsPublished = true;

    public void Unpublish() => IsPublished = false;
}
