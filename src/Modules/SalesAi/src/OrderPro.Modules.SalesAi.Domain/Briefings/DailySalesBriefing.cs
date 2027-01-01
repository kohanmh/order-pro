using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Briefings;

public sealed class DailySalesBriefing : AggregateRoot<Guid>
{
    private DailySalesBriefing() { }

    private DailySalesBriefing(Guid id) : base(id)
    {
    }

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

    public static Result<DailySalesBriefing> Write(
        Guid visitorUserId,
        DateOnly briefingDate,
        string body,
        DateTime now,
        DailySalesBriefingDetails? details = null)
    {
        string text = ResolveBody(body, details);
        if (text.Length > 8000)
        {
            return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
        }

        if (details is null)
        {
            if (visitorUserId == Guid.Empty || text.Length == 0)
            {
                return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
            }
        }
        else if (SalesAiText.EmptyToNull(details.CreatedBy) is null || details.MaxDiscountPercent is null)
        {
            return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
        }

        var briefing = new DailySalesBriefing(Guid.NewGuid())
        {
            VisitorUserId = visitorUserId,
            CreatedBy = details is null ? visitorUserId : details.CreatedBy,
            BriefingDate = briefingDate,
            Title = TitleFrom(text),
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
        briefing.Apply(details, isCreate: true);
        return briefing;
    }

    public Result Update(
        Guid visitorUserId,
        DateOnly briefingDate,
        string body,
        DateTime now,
        DailySalesBriefingDetails details)
    {
        if (SalesAiText.EmptyToNull(details.CreatedBy) is null || details.MaxDiscountPercent is null)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        string text = ResolveBody(body, details);
        if (text.Length > 8000)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        VisitorUserId = visitorUserId;
        BriefingDate = briefingDate;
        Replace(body, now, details);
        return Result.Success();
    }

    public void Replace(string body) => Replace(body, CreatedAtUtc, null);

    public void Replace(string body, DateTime now, DailySalesBriefingDetails? details)
    {
        string text = ResolveBody(body, details);
        if (text.Length is > 0 and <= 8000)
        {
            Body = text;
            Notes = text;
            Title = TitleFrom(text);
        }

        Apply(details, isCreate: false);
        UpdatedAtUtc = now;
    }

    public void Publish() => IsPublished = true;

    public void Unpublish() => IsPublished = false;

    private void Apply(DailySalesBriefingDetails? details, bool isCreate)
    {
        if (details is null)
        {
            return;
        }

        if (details.CreatedBy is Guid createdBy)
        {
            CreatedBy = SalesAiText.EmptyToNull(createdBy);
        }

        if (!string.IsNullOrWhiteSpace(details.Title))
        {
            Title = SalesAiText.Trim(details.Title, 200);
        }

        if (details.Notes is not null)
        {
            Notes = SalesAiText.Trim(details.Notes, 8000);
        }

        if (details.RevenueTarget is decimal revenue)
        {
            RevenueTarget = revenue;
        }

        if (details.MaxDiscountPercent is decimal discount)
        {
            MaxDiscountPercent = discount;
        }

        PushBrandsJson = JsonOrEmptyArray(details.PushBrandsJson, PushBrandsJson, isCreate);
        PushProductIdsJson = JsonOrEmptyArray(details.PushProductIdsJson, PushProductIdsJson, isCreate);
        MandatoryProductIdsJson = JsonOrEmptyArray(details.MandatoryProductIdsJson, MandatoryProductIdsJson, isCreate);
        PriorityCustomerIdsJson = JsonOrEmptyArray(details.PriorityCustomerIdsJson, PriorityCustomerIdsJson, isCreate);
        PriorityStoreIdsJson = JsonOrEmptyArray(details.PriorityStoreIdsJson, PriorityStoreIdsJson, isCreate);

        if (details.PromoOfWeek is not null)
        {
            PromoOfWeek = SalesAiText.Trim(details.PromoOfWeek, 4000);
        }

        if (details.IsPublished is bool published)
        {
            IsPublished = published;
        }
    }

    private static string ResolveBody(string? body, DailySalesBriefingDetails? details)
    {
        string text = (body ?? string.Empty).Trim();
        if (text.Length > 0)
        {
            return text;
        }

        string title = (details?.Title ?? string.Empty).Trim();
        if (title.Length > 0)
        {
            return title;
        }

        return (details?.Notes ?? string.Empty).Trim();
    }

    private static string TitleFrom(string text)
    {
        string title = text.Split('\n')[0].Trim();
        return title.Length > 200 ? title[..200] : title;
    }

    private static string JsonOrEmptyArray(string? incoming, string current, bool isCreate)
    {
        if (incoming is null)
        {
            return isCreate ? "[]" : current;
        }

        return string.IsNullOrWhiteSpace(incoming) ? "[]" : SalesAiText.Trim(incoming, 4000);
    }
}
