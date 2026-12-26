namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

public sealed record GetAdminReturnsQuery(
    string? Status,
    Guid? OrderId,
    int? Limit,
    string SearchTerm = "")
    : IQuery<IReadOnlyList<AdminReturnListItemResponse>>;
