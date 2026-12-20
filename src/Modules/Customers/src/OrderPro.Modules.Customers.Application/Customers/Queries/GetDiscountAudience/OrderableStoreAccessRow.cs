using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record OrderableStoreAccessRow(
    bool CustomerFound,
    bool CustomerActive,
    bool IsMember,
    bool StoreFound,
    bool StoreActive,
    bool StoreBelongs,
    bool Restricted,
    bool Assigned);
