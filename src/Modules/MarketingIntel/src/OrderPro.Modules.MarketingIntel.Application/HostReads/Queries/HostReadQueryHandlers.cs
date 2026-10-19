using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries;

internal sealed class ListHostCustomersQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostCustomersQuery, PaginatedResult<HostCustomerResponse>>
{
    public async Task<Result<PaginatedResult<HostCustomerResponse>>> Handle(
        ListHostCustomersQuery request,
        CancellationToken cancellationToken) =>
        await host.ListCustomersAsync(request.Page, request.PageSize, request.SearchTerm, cancellationToken);
}

internal sealed class GetHostCustomerQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostCustomerQuery, HostCustomerResponse>
{
    public async Task<Result<HostCustomerResponse>> Handle(GetHostCustomerQuery request, CancellationToken cancellationToken)
    {
        HostCustomerResponse? item = await host.GetCustomerAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostCustomerResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}

internal sealed class ListHostStoresQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostStoresQuery, PaginatedResult<HostStoreResponse>>
{
    public async Task<Result<PaginatedResult<HostStoreResponse>>> Handle(
        ListHostStoresQuery request,
        CancellationToken cancellationToken) =>
        await host.ListStoresAsync(
            request.Page,
            request.PageSize,
            request.CustomerId,
            request.SearchTerm,
            cancellationToken);
}

internal sealed class GetHostStoreQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostStoreQuery, HostStoreResponse>
{
    public async Task<Result<HostStoreResponse>> Handle(GetHostStoreQuery request, CancellationToken cancellationToken)
    {
        HostStoreResponse? item = await host.GetStoreAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostStoreResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}

internal sealed class ListHostOrdersQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostOrdersQuery, IReadOnlyList<HostOrderResponse>>
{
    public async Task<Result<IReadOnlyList<HostOrderResponse>>> Handle(
        ListHostOrdersQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListOrdersAsync(request.CustomerId, request.StoreId, cancellationToken));
}

internal sealed class GetHostOrderQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostOrderQuery, HostOrderResponse>
{
    public async Task<Result<HostOrderResponse>> Handle(GetHostOrderQuery request, CancellationToken cancellationToken)
    {
        HostOrderResponse? item = await host.GetOrderAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostOrderResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}

internal sealed class GetHostOrderEconomicsQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostOrderEconomicsQuery, HostOrderEconomicsResponse>
{
    public async Task<Result<HostOrderEconomicsResponse>> Handle(
        GetHostOrderEconomicsQuery request,
        CancellationToken cancellationToken)
    {
        HostOrderEconomicsResponse? item = await host.GetOrderEconomicsAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostOrderEconomicsResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}

internal sealed class ListHostProductsQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostProductsQuery, PaginatedResult<HostProductResponse>>
{
    public async Task<Result<PaginatedResult<HostProductResponse>>> Handle(
        ListHostProductsQuery request,
        CancellationToken cancellationToken) =>
        await host.ListProductsAsync(request.Page, request.PageSize, request.SearchTerm, cancellationToken);
}

internal sealed class GetHostProductQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostProductQuery, HostProductResponse>
{
    public async Task<Result<HostProductResponse>> Handle(GetHostProductQuery request, CancellationToken cancellationToken)
    {
        HostProductResponse? item = await host.GetProductAsync(request.Id, cancellationToken);
        return item is null
            ? Result.Failure<HostProductResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}

internal sealed class ListHostStockQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostStockQuery, IReadOnlyList<HostStockResponse>>
{
    public async Task<Result<IReadOnlyList<HostStockResponse>>> Handle(
        ListHostStockQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListStockAsync(request.ProductId, cancellationToken));
}

internal sealed class ListHostCartsQueryHandler(IHostDirectory host)
    : IQueryHandler<ListHostCartsQuery, IReadOnlyList<HostCartResponse>>
{
    public async Task<Result<IReadOnlyList<HostCartResponse>>> Handle(
        ListHostCartsQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await host.ListCartsAsync(request.CustomerId, cancellationToken));
}

internal sealed class GetHostIdentityQueryHandler(IHostDirectory host)
    : IQueryHandler<GetHostIdentityQuery, HostIdentityResponse>
{
    public async Task<Result<HostIdentityResponse>> Handle(GetHostIdentityQuery request, CancellationToken cancellationToken)
    {
        HostIdentityResponse? item = await host.GetIdentityAsync(request.UserId, cancellationToken);
        return item is null
            ? Result.Failure<HostIdentityResponse>(MarketingIntelErrors.NotFound)
            : item;
    }
}
