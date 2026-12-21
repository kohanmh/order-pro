using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers.CustomerCreditLedgers;

public sealed class CustomerCreditLedger : Entity<Guid>
{
    private CustomerCreditLedger()
    {
    }

    private CustomerCreditLedger(
        Guid id,
        Guid customerId,
        CreditChangeType changeType,
        decimal amount,
        decimal balanceBefore,
        decimal balanceAfter,
        string idempotencyKey,
        Guid? orderId,
        string description,
        Guid? createdByUserId,
        DateTime createdAtUtc)
        : base(id)
    {
        CustomerId = customerId;
        ChangeType = changeType;
        Amount = amount;
        BalanceBefore = balanceBefore;
        BalanceAfter = balanceAfter;
        IdempotencyKey = idempotencyKey;
        OrderId = orderId;
        Description = description;
        CreatedByUserId = createdByUserId;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid CustomerId { get; private set; }
    public CreditChangeType ChangeType { get; private set; }
    public decimal Amount { get; private set; }
    public decimal BalanceBefore { get; private set; }
    public decimal BalanceAfter { get; private set; }
    public string IdempotencyKey { get; private set; } = string.Empty;
    public Guid? OrderId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public Guid? CreatedByUserId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public Customer Customer { get; private set; } = null!;

    public static CustomerCreditLedger Create(
        Guid customerId,
        CreditChangeType changeType,
        decimal amount,
        decimal balanceBefore,
        decimal balanceAfter,
        string idempotencyKey,
        Guid? orderId,
        string description,
        Guid? createdByUserId,
        DateTime createdAtUtc)
    {
        return new CustomerCreditLedger(
            Guid.NewGuid(),
            customerId,
            changeType,
            amount,
            balanceBefore,
            balanceAfter,
            idempotencyKey,
            orderId,
            description,
            createdByUserId,
            createdAtUtc);
    }

    public bool Matches(
        Guid customerId,
        CreditChangeType changeType,
        decimal? amount,
        decimal? targetBalance,
        Guid? orderId) =>
        CustomerId == customerId
        && ChangeType == changeType
        && OrderId == orderId
        && (!amount.HasValue || Amount == amount.Value)
        && (!targetBalance.HasValue || BalanceAfter == targetBalance.Value);

    public bool MatchesAdjustment(Guid customerId, decimal targetBalance, Guid actorUserId, string description)
    {
        int auditSuffix = Description.LastIndexOf("\nPrevious used balance: ", StringComparison.Ordinal);
        ReadOnlySpan<char> recordedDescription = auditSuffix < 0
            ? Description.AsSpan()
            : Description.AsSpan(0, auditSuffix);

        return Matches(customerId, CreditChangeType.Adjust, null, Customer.NormalizeCredit(targetBalance), null)
            && CreatedByUserId == actorUserId
            && recordedDescription.SequenceEqual(description.AsSpan().Trim());
    }
}
