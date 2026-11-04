namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.ListSegments;

public sealed record ListedSegment(Guid Id, string Name, string QueryDefinition, DateTime CreatedAtUtc);
