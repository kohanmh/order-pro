using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.Access;

internal sealed record GetCurrentStorefrontQuery(Guid UserId, Guid CustomerId, Guid StoreId)
    : IQuery<CustomerStorefrontAudience>;
