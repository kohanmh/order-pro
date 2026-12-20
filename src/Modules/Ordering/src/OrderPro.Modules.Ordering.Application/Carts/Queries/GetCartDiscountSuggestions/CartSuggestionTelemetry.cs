namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Per-request counters recorded at the actual inventory, preview, and quote
/// call sites. Estimated batch formulas are not used as telemetry values.
/// </summary>
internal sealed class CartSuggestionTelemetry
{
    private static readonly AsyncLocal<CartSuggestionTelemetry?> CurrentValue = new();

    public static CartSuggestionTelemetry? Current => CurrentValue.Value;

    public int InventoryRequestCount;
    public int InventoryBatchCount;
    public int InventoryFailedCount;
    public int PricePreviewCallCount;
    public int PricePreviewBatchCount;
    public int BaselineQuoteCount;
    public int ProposedQuoteCount;
    public int DuplicateQuoteSkippedCount;
    public int SqlCommandCount;

    public static CartSuggestionTelemetry Begin()
    {
        var telemetry = new CartSuggestionTelemetry();
        CurrentValue.Value = telemetry;
        return telemetry;
    }

    public static void End() => CurrentValue.Value = null;

    public void AddInventoryLookup(int keyCount)
    {
        if (keyCount <= 0)
        {
            return;
        }

        Interlocked.Increment(ref InventoryRequestCount);
    }

    public void AddInventoryBatch() => Interlocked.Increment(ref InventoryBatchCount);

    public void AddInventoryFailed(int count) => Interlocked.Add(ref InventoryFailedCount, count);

    public void AddPricePreviewCall() => Interlocked.Increment(ref PricePreviewCallCount);

    public void AddPricePreviewBatch() => Interlocked.Increment(ref PricePreviewBatchCount);

    public void AddSqlCommand() => Interlocked.Increment(ref SqlCommandCount);
}
