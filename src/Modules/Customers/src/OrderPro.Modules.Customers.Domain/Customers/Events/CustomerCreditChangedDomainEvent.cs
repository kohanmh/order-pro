using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers.Events;

public sealed class CustomerCreditChangedDomainEvent(
    Guid customerId,
    string changeType,
    decimal amount,
    decimal balanceBefore,
    decimal balanceAfter,
    Guid? orderId) : DomainEvent
{
    public Guid CustomerId { get; init; } = customerId;
    public string ChangeType { get; init; } = changeType;
    public decimal Amount { get; init; } = amount;
    public decimal BalanceBefore { get; init; } = balanceBefore;
    public decimal BalanceAfter { get; init; } = balanceAfter;
    public Guid? OrderId { get; init; } = orderId;
}
