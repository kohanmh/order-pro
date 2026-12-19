using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;

internal sealed class GetCustomerQueryHandler(ICustomerReadRepository repository)
    : IQueryHandler<GetCustomerQuery, CustomerResponse>
{
    public async Task<Result<CustomerResponse>> Handle(GetCustomerQuery request, CancellationToken cancellationToken)
    {
        CustomerResponse? customer = await repository.GetByIdAsync(request.CustomerId, cancellationToken);
        return customer is null
            ? Result.Failure<CustomerResponse>(CustomerErrors.NotFound(request.CustomerId))
            : Result.Success(customer);
    }
}
