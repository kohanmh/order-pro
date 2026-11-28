namespace OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;

public sealed class PricingMutationReceipt
{
    private PricingMutationReceipt()
    {
    }

    private PricingMutationReceipt(Guid id, string key, string fingerprint, Guid resourceId, DateTime now)
    {
        Id = id;
        Key = key;
        Fingerprint = fingerprint;
        ResourceId = resourceId;
        CreatedAtUtc = now;
    }

    public Guid Id { get; private set; }
    public string Key { get; private set; } = null!;
    public string Fingerprint { get; private set; } = null!;
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static PricingMutationReceipt Create(string key, string fingerprint, Guid resourceId, DateTime now)
    {
        return new PricingMutationReceipt(Guid.NewGuid(), key, fingerprint, resourceId, now);
    }
}
