

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

public sealed record SearchAdminOrdersResponse(
    IReadOnlyList<SearchAdminOrderResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchAdminOrderResponse(Guid Id, string Name);
