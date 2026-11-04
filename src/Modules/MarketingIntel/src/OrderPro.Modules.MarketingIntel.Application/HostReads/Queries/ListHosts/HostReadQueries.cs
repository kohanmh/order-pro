using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts;

public sealed record ListHostCustomersQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<HostCustomerResponse>>;

public sealed record GetHostCustomerQuery(Guid Id) : IQuery<HostCustomerResponse>;

public sealed record ListHostStoresQuery(int Page, int PageSize, Guid? CustomerId, string SearchTerm = "")
    : IQuery<PaginatedResult<HostStoreResponse>>;

public sealed record GetHostStoreQuery(Guid Id) : IQuery<HostStoreResponse>;

public sealed record ListHostOrdersQuery(Guid? CustomerId, Guid? StoreId)
    : IQuery<IReadOnlyList<HostOrderResponse>>;

public sealed record GetHostOrderQuery(Guid Id) : IQuery<HostOrderResponse>;

public sealed record GetHostOrderEconomicsQuery(Guid Id) : IQuery<HostOrderEconomicsResponse>;

public sealed record ListHostProductsQuery(int Page, int PageSize, string SearchTerm = "")
    : IQuery<PaginatedResult<HostProductResponse>>;

public sealed record GetHostProductQuery(Guid Id) : IQuery<HostProductResponse>;

public sealed record ListHostStockQuery(Guid? ProductId) : IQuery<IReadOnlyList<HostStockResponse>>;

public sealed record ListHostCartsQuery(Guid? CustomerId) : IQuery<IReadOnlyList<HostCartResponse>>;

public sealed record GetHostIdentityQuery(Guid UserId) : IQuery<HostIdentityResponse>;
