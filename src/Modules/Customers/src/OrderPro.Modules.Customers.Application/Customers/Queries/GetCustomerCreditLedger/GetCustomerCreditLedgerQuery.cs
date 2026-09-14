using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

public sealed record GetCustomerCreditLedgerQuery(Guid CustomerId) : IQuery<IReadOnlyList<CustomerCreditLedgerResponse>>;

public sealed record CustomerCreditLedgerResponse(
    Guid Id,
    Guid CustomerId,
    string ChangeType,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    string IdempotencyKey,
    Guid? OrderId,
    string Description,
    Guid? CreatedByUserId,
    DateTime CreatedAtUtc);
