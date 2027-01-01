namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;

public sealed record GetBriefingsRow(
        Guid Id,
        Guid VisitorUserId,
        string Title,
        decimal? MaxDiscountPercent,
        decimal RevenueTarget,
        DateTime BriefingDate,
        bool IsPublished);
