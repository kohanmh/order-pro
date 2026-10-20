namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

public sealed record SearchBriefingsResponse(
    IReadOnlyList<SearchBriefingResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchBriefingResponse(Guid Id, string Name);
