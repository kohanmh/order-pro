using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetDiscountAudience;

internal sealed record GetDiscountCategoriesQuery(Guid UserId, Guid CustomerId, Guid? StoreId)
    : IQuery<CustomerDiscountCategories>;
