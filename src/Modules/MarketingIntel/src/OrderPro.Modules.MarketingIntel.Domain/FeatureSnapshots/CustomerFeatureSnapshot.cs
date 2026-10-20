using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;

public sealed class CustomerFeatureSnapshot
{
    private CustomerFeatureSnapshot()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Version { get; private set; } = "v1";
    public string ValuesJson { get; private set; } = "{}";
    public DateTime SnapshotAtUtc { get; private set; }

    public static Result<CustomerFeatureSnapshot> Capture(Guid userId, string? version, string? valuesJson, DateTime now, Guid? customerId = null)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure<CustomerFeatureSnapshot>(MarketingIntelErrors.Invalid);
        }

        return new CustomerFeatureSnapshot
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? "v1" : version, 32),
            ValuesJson = string.IsNullOrWhiteSpace(valuesJson) ? "{}" : valuesJson.Trim(),
            SnapshotAtUtc = now
        };
    }

    public Result Update(string? version, string? valuesJson, Guid? customerId)
    {
        Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? Version : version, 32);
        if (!string.IsNullOrWhiteSpace(valuesJson))
        {
            ValuesJson = valuesJson.Trim();
        }

        CustomerId = customerId is null ? CustomerId : CustomerEvent.EmptyToNull(customerId);
        return Result.Success();
    }
}
