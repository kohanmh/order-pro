using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Models;

public sealed class ModelRegistry : AggregateRoot<Guid>
{
    private ModelRegistry()
    {
    }

    private ModelRegistry(Guid id) : base(id)
    {
    }

    public string Name { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public string Status { get; private set; } = "draft";
    public string MetricsJson { get; private set; } = "{}";
    public string FeatureSchemaJson { get; private set; } = "{}";
    public Guid? OwnerId { get; private set; }
    public string Notes { get; private set; } = string.Empty;
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ModelRegistry> Register(
        string name,
        string version,
        string? metricsJson,
        string? featureSchemaJson,
        Guid? ownerId,
        string? notes,
        DateTime now)
    {
        string normalizedName = (name ?? string.Empty).Trim();
        string normalizedVersion = (version ?? string.Empty).Trim();
        if (normalizedName.Length is 0 or > 120 || normalizedVersion.Length is 0 or > 32)
        {
            return Result.Failure<ModelRegistry>(MarketingIntelErrors.Invalid);
        }

        return new ModelRegistry(Guid.NewGuid())
        {
            Name = normalizedName,
            Version = normalizedVersion,
            Status = "draft",
            MetricsJson = string.IsNullOrWhiteSpace(metricsJson) ? "{}" : metricsJson.Trim(),
            FeatureSchemaJson = string.IsNullOrWhiteSpace(featureSchemaJson) ? "{}" : featureSchemaJson.Trim(),
            OwnerId = CustomerEvent.EmptyToNull(ownerId),
            Notes = CustomerEvent.Trim(notes, 500),
            CreatedAtUtc = now
        };
    }

    public Result Update(
        string name,
        string version,
        string? metricsJson,
        string? featureSchemaJson,
        Guid? ownerId,
        string? notes)
    {
        string normalizedName = (name ?? string.Empty).Trim();
        string normalizedVersion = (version ?? string.Empty).Trim();
        if (normalizedName.Length is 0 or > 120 || normalizedVersion.Length is 0 or > 32)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalizedName;
        Version = normalizedVersion;
        MetricsJson = string.IsNullOrWhiteSpace(metricsJson) ? "{}" : metricsJson.Trim();
        FeatureSchemaJson = string.IsNullOrWhiteSpace(featureSchemaJson) ? "{}" : featureSchemaJson.Trim();
        OwnerId = CustomerEvent.EmptyToNull(ownerId);
        Notes = CustomerEvent.Trim(notes, 500);
        return Result.Success();
    }
}
