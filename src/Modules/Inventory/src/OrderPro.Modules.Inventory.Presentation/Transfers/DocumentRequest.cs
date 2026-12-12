namespace OrderPro.Modules.Inventory.Presentation.Transfers;

internal sealed class DocumentRequest
{
    public string RowVersion { get; init; } = string.Empty;
    public string IdempotencyKey { get; init; } = string.Empty;
}
