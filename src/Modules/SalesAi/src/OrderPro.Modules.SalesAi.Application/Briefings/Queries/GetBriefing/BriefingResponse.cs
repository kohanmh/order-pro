using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefing;

public sealed record BriefingResponse(
    Guid Id,
    BriefingNamedRef Visitor,
    BriefingNamedRef? CreatedBy,
    DateOnly BriefingDate,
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
