namespace OrderPro.Modules.Catalog.Domain.CatalogMutationReceipts;

public sealed class CatalogMutationReceipt
{
    private CatalogMutationReceipt()
    {
    }

    private CatalogMutationReceipt(Guid id, string key, string fingerprint, Guid resourceId, DateTime now)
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

    public static CatalogMutationReceipt Create(string key, string fingerprint, Guid resourceId, DateTime now)
    {
        return new CatalogMutationReceipt(Guid.NewGuid(), key, fingerprint, resourceId, now);
    }
}
