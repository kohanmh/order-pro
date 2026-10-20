namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

public sealed record BriefingItemResponse(
    Guid Id,
    BriefingNamedRef Visitor,
    string Title,
    decimal? MaxDiscountPercent,
    decimal RevenueTarget,
    DateOnly BriefingDate,
    bool IsPublished);
