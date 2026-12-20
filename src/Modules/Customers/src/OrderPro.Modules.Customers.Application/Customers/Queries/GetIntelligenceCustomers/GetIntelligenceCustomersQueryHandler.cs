using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;

internal sealed class GetIntelligenceCustomersQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetIntelligenceCustomersQuery, IReadOnlyList<IntelligenceCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceCustomerResponse>>> Handle(
        GetIntelligenceCustomersQuery request,
        CancellationToken cancellationToken)
    {

        IReadOnlyList<IntelligenceCustomerResponse> items = await repository.GetIntelligenceCustomersAsync(cancellationToken);

        return Result.Success(items);
    }
}

internal sealed class GetIntelligenceCustomerQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetIntelligenceCustomerQuery, IntelligenceCustomerResponse>
{
    public async Task<Result<IntelligenceCustomerResponse>> Handle(
        GetIntelligenceCustomerQuery request,
        CancellationToken cancellationToken)
    {

        IntelligenceCustomerResponse? item =
            await repository.GetIntelligenceCustomerAsync(request.CustomerId, cancellationToken);

        return item is null
            ? Result.Failure<IntelligenceCustomerResponse>(CustomerErrors.NotFound(request.CustomerId))
            : item;
    }
}
