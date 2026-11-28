namespace OrderPro.Modules.Customers.Domain.Customers.CustomerMutationReceipts;

public sealed class CustomerMutationReceipt
{
    private CustomerMutationReceipt() { }
    private CustomerMutationReceipt(Guid id, string key, string fingerprint, Guid resourceId, DateTime now)
    {
        Id = id;
        Key = key;
        Fingerprint = fingerprint;
        ResourceId = resourceId;
        CreatedAt = now;
    }
    public Guid Id { get; private set; }
    public string Key { get; private set; }
    public string Fingerprint { get; private set; }
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static CustomerMutationReceipt Create(string key, string fingerprint, Guid resourceId, DateTime now)
    {
        return new CustomerMutationReceipt(Guid.NewGuid(), key, fingerprint, resourceId, now);
    }
}