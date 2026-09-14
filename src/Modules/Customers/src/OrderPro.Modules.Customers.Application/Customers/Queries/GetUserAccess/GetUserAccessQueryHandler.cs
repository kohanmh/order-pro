using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetUserAccess;

internal sealed class GetUserAccessQueryHandler(ICustomerAccessRepository accessRepository)
    : IQueryHandler<GetUserAccessQuery, UserAccessResponse>
{
    public async Task<Result<UserAccessResponse>> Handle(GetUserAccessQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> customers = await accessRepository.GetCustomerIdsAsync(request.UserId, cancellationToken);
        IReadOnlyList<Guid> stores = await accessRepository.GetStoreIdsAsync(request.UserId, cancellationToken);
        return new UserAccessResponse(request.UserId, customers, stores);
    }
}
