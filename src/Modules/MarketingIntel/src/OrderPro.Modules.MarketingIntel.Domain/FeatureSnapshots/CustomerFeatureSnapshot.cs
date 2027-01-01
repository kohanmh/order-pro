using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.FeatureSnapshots;

public sealed class CustomerFeatureSnapshot : AggregateRoot<Guid>
{
    private CustomerFeatureSnapshot()
    {
    }

    private CustomerFeatureSnapshot(Guid id) : base(id)
    {
    }

    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Version { get; private set; } = "v1";
    public string ValuesJson { get; private set; } = "{}";
    public DateTime SnapshotAtUtc { get; private set; }

    public static Result<CustomerFeatureSnapshot> Capture(Guid customerId, string? version, string? valuesJson, DateTime now)
    {
        if (customerId == Guid.Empty)
        {
            return Result.Failure<CustomerFeatureSnapshot>(MarketingIntelErrors.Invalid);
        }

        return new CustomerFeatureSnapshot(Guid.NewGuid())
        {
            UserId = Guid.Empty,
            CustomerId = customerId,
            Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? "v1" : version, 32),
            ValuesJson = NormalizeValuesJson(valuesJson),
            SnapshotAtUtc = now
        };
    }

    public Result Update(string? version, string? valuesJson, Guid? customerId)
    {
        Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? Version : version, 32);
        if (!string.IsNullOrWhiteSpace(valuesJson))
        {
            ValuesJson = NormalizeValuesJson(valuesJson);
        }

        CustomerId = customerId is null ? CustomerId : CustomerEvent.EmptyToNull(customerId);
        return Result.Success();
    }

    private static string NormalizeValuesJson(string? valuesJson)
    {
        if (string.IsNullOrWhiteSpace(valuesJson))
        {
            return "{}";
        }

        string trimmed = valuesJson.Trim();
        return trimmed.Length == 0 ? "{}" : trimmed;
    }
}
