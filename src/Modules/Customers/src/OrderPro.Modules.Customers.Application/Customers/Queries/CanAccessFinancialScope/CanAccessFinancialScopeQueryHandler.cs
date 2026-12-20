using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.CanAccessFinancialScope;

internal sealed class CanAccessFinancialScopeQueryHandler(ICustomerAccessCommandRepository accessRepository)
    : IQueryHandler<CanAccessFinancialScopeQuery, bool>
{
    public async Task<Result<bool>> Handle(CanAccessFinancialScopeQuery request, CancellationToken cancellationToken)
    {
        bool isMember = await accessRepository.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken);
        return CustomerAccessPolicy.CanAccessFinancialScope(isMember);
    }
}
