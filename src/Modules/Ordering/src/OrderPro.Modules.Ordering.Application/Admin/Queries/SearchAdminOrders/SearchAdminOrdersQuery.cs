using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

public sealed record SearchAdminOrdersQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    string? Status,
    Guid? VendorBranchId) : IQuery<SearchAdminOrdersResponse>;
