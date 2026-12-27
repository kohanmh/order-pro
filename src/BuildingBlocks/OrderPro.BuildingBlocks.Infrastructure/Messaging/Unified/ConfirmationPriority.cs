namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Keep the turn on the worker, not on the scoped processor. A batch or poll must not
// reset the ordinary slot. Both classes use the existing fresh/retry order.
internal sealed class ConfirmationPriority(int burst)
{
    internal int Turn { get; private set; }
    internal int Burst => burst;
    internal bool PreferReceipt => Turn < burst;
    internal void Advance() => Turn = Turn == burst ? 0 : Turn + 1;
}
