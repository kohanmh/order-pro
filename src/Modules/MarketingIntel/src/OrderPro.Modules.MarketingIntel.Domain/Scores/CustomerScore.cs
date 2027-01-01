using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Scores;

public sealed class CustomerScore : AggregateRoot<Guid>
{
    private CustomerScore()
    {
    }

    private CustomerScore(Guid id) : base(id)
    {
    }

    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string ScoreName { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public string Label { get; private set; } = string.Empty;
    public DateTime ComputedAtUtc { get; private set; }

    public static Result<CustomerScore> Record(Guid userId, string scoreName, decimal value, DateTime now, Guid? customerId = null, string? label = null)
    {
        string name = (scoreName ?? string.Empty).Trim();
        if (userId == Guid.Empty || name.Length is 0 or > 64)
        {
            return Result.Failure<CustomerScore>(MarketingIntelErrors.Invalid);
        }

        return new CustomerScore(Guid.NewGuid())
        {
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            ScoreName = name,
            Value = value,
            Label = CustomerEvent.Trim(label, 64),
            ComputedAtUtc = now
        };
    }

    public void Replace(decimal value, DateTime now, Guid? customerId = null)
    {
        Value = value;
        ComputedAtUtc = now;
        if (customerId is not null)
        {
            CustomerId = CustomerEvent.EmptyToNull(customerId);
        }
    }
}
