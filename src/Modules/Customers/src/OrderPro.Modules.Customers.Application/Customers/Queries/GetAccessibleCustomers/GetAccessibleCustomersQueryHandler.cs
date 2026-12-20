using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;

internal sealed class GetAccessibleCustomersQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetAccessibleCustomersQuery, IReadOnlyList<AccessibleCustomerResponse>>
{
    public async Task<Result<IReadOnlyList<AccessibleCustomerResponse>>> Handle(
        GetAccessibleCustomersQuery request,
        CancellationToken cancellationToken) =>
        Result.Success(await repository.GetAccessibleAsync(request.UserId, cancellationToken));
}
