namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.ListBriefings;

public sealed record ListedBriefing(Guid Id, Guid VisitorUserId, DateOnly BriefingDate, bool IsPublished);
