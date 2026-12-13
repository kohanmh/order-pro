namespace OrderPro.Modules.Inventory.Domain.Operations;

public sealed class InventoryOperation : Entity
{
    private InventoryOperation()
    {
    }

    private InventoryOperation(
        Guid id,
        string operation,
        string idempotencyKey,
        string requestFingerprint,
        Guid resourceId,
        DateTime createdAtUtc)
        : base(id)
    {
        Operation = operation;
        IdempotencyKey = idempotencyKey;
        RequestFingerprint = requestFingerprint;
        ResourceId = resourceId;
        CreatedAtUtc = createdAtUtc;
    }

    public string Operation { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public Guid ResourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<InventoryOperation> Create(
        string operation,
        string key,
        string fingerprint,
        Guid resourceId,
        DateTime now)
    {
        if (resourceId == Guid.Empty)
        {
            return Result.Failure<InventoryOperation>(InventoryDocumentErrors.IdentifiersRequired);
        }

        Result<string> operationText = InventoryText.Required(operation, 50, InventoryDocumentErrors.InvalidOperationText);
        if (operationText.IsFailure)
        {
            return Result.Failure<InventoryOperation>(operationText.Error);
        }

        Result<string> idempotencyKey = InventoryText.Required(key, 160, InventoryDocumentErrors.InvalidOperationText);
        if (idempotencyKey.IsFailure)
        {
            return Result.Failure<InventoryOperation>(idempotencyKey.Error);
        }

        Result<string> requestFingerprint = InventoryText.Required(fingerprint, 64, InventoryDocumentErrors.InvalidFingerprint);
        if (requestFingerprint.IsFailure || requestFingerprint.Value.Length != 64)
        {
            return Result.Failure<InventoryOperation>(InventoryDocumentErrors.InvalidFingerprint);
        }

        return new InventoryOperation(
            Guid.NewGuid(),
            operationText.Value,
            idempotencyKey.Value,
            requestFingerprint.Value,
            resourceId,
            now);
    }
}
