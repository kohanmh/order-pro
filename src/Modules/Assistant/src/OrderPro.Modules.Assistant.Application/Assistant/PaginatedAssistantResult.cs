namespace OrderPro.Modules.Assistant.Application.Assistant;

public sealed record PaginatedAssistantResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
