using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Domain.Customers;

using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

internal sealed class GetIntelligenceCustomersQueryHandler(ICustomerQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetIntelligenceCustomersQuery, IReadOnlyList<IntelligenceCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCustomerResponse>>> Handle(
        GetIntelligenceCustomersQuery request,
        CancellationToken cancellationToken)
    {
        Result access = await authorization.RequireDirectoryReadAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IReadOnlyList<IntelligenceCustomerResponse>>(access.Error);
        }

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        IReadOnlyList<IntelligenceCustomerResponse> items = await repository.GetIntelligenceCustomersAsync(term.Length == 0 ? null : term, cancellationToken);

        return Result.Success(items);
    }
}

internal sealed class GetIntelligenceCustomerQueryHandler(ICustomerQueryRepository repository, ICustomerSearchScope authorization)
    : IQueryHandler<GetIntelligenceCustomerQuery, IntelligenceCustomerResponse>
{
    public async Task<Result<IntelligenceCustomerResponse>> Handle(
        GetIntelligenceCustomerQuery request,
        CancellationToken cancellationToken)
    {
        Result access = await authorization.RequireDirectoryReadAsync(request.CallerId, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<IntelligenceCustomerResponse>(access.Error);
        }

        IntelligenceCustomerResponse? item =
            await repository.GetIntelligenceCustomerAsync(request.CustomerId, cancellationToken);

        return item is null
            ? Result.Failure<IntelligenceCustomerResponse>(CustomerErrors.NotFound(request.CustomerId))
            : item;
    }
}
