using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;

public sealed class CustomerMutationReceipt : Entity<Guid>
{
    private CustomerMutationReceipt() { }
    private CustomerMutationReceipt(Guid id, string key, string fingerprint, Guid resourceId, DateTime now)
        : base(id)
    {
        Key = key;
        Fingerprint = fingerprint;
        ResourceId = resourceId;
        CreatedAt = now;
    }
    public string Key { get; private set; }
    public string Fingerprint { get; private set; }
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static CustomerMutationReceipt Create(string key, string fingerprint, Guid resourceId, DateTime now)
    {
        return new CustomerMutationReceipt(Guid.NewGuid(), key, fingerprint, resourceId, now);
    }

    public static CustomerMutationReceipt CreateForEvent(Guid eventId, string key, string fingerprint, Guid resourceId, DateTime now) =>
        new(eventId, key, fingerprint, resourceId, now);
}
