using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

internal sealed class GetCustomerCreditLedgerQueryHandler(ICustomerQueryRepository repository)
    : IQueryHandler<GetCustomerCreditLedgerQuery, PaginatedResult<CustomerCreditLedgerResponse>>
{
    public async Task<Result<PaginatedResult<CustomerCreditLedgerResponse>>> Handle(
        GetCustomerCreditLedgerQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty, 20);

        if (request.CustomerId is Guid customerId)
        {
            bool exists = await repository.CustomerExistsForCreditLedgerAsync(customerId, cancellationToken);
            if (!exists)
            {
                return Result.Failure<PaginatedResult<CustomerCreditLedgerResponse>>(
                    CustomerErrors.NotFound(customerId));
            }
        }

        string? changeType = string.IsNullOrWhiteSpace(request.ChangeType)
            ? null
            : request.ChangeType.Trim();
        string? orderNumber = string.IsNullOrWhiteSpace(request.OrderNumber)
            ? null
            : request.OrderNumber.Trim();

        (int totalCount, IReadOnlyList<CustomerCreditLedgerResponse> items) = await repository.GetCustomerCreditLedgerPageAsync(request.CustomerId, changeType, orderNumber, request.FromUtc, request.ToUtc, page, pageSize, cancellationToken);

        return new PaginatedResult<CustomerCreditLedgerResponse>([.. items], page, pageSize, totalCount);
    }
}
