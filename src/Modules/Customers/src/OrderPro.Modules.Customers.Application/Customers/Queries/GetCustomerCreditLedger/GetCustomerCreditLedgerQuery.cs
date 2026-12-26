using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

public sealed record GetCustomerCreditLedgerQuery(
    Guid? CustomerId,
    int Page = 1,
    int PageSize = 20,
    string? ChangeType = null,
    string? OrderNumber = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string SearchTerm = "") : IQuery<PaginatedResult<CustomerCreditLedgerResponse>>;

public sealed record CustomerCreditLedgerResponse(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    string ChangeType,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    string IdempotencyKey,
    Guid? OrderId,
    string? OrderNumber,
    string Description,
    Guid? CreatedByUserId,
    DateTime CreatedAtUtc);
