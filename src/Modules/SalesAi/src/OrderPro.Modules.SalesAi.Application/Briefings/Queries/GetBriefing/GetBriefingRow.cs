namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

public sealed record GetBriefingRow(
        Guid Id,
        Guid VisitorUserId,
        Guid? CreatedBy,
        DateTime BriefingDate,
        string Title,
        string Notes,
        string Body,
        decimal RevenueTarget,
        decimal? MaxDiscountPercent,
        string PushBrandsJson,
        string PushProductIdsJson,
        string MandatoryProductIdsJson,
        string PromoOfWeek,
        string PriorityCustomerIdsJson,
        string PriorityStoreIdsJson,
        bool IsPublished,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);
