namespace OrderPro.Modules.Inventory.Domain.Documents;

internal static class InventoryDocumentNumber
{
    public static Result<string> Normalize(string? value)
    {
        string text = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (text.Length is 0 or > 60)
        {
            return Result.Failure<string>(InventoryDocumentErrors.InvalidNumber);
        }

        return text;
    }
}
