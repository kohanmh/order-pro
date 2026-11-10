using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;

public sealed record GetCustomerCategoryQuery(Guid Id) : IQuery<CustomerCategoryDetailResponse>;
