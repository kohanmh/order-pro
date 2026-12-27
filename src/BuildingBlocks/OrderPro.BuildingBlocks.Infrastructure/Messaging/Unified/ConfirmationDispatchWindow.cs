namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

// Each lane owns its own credit window, including lanes on other replicas. A committed
// SQL sample followed by at most 64 first claims allows up to 64 outstanding credits per
// other lane above the limit. No credits are durable; a restart samples the database again.
internal sealed class ConfirmationDispatchWindow
{
    private const int MaximumCredits = 64;
    private long nextSample;

    internal bool CanAdmit => Available > 0;
    internal int Available { get; private set; }
    internal bool ShouldSample => Available == 0 && Environment.TickCount64 >= nextSample;

    internal void Refill(int limit, int occupied)
    {
        Available = Math.Clamp(limit - occupied, 0, MaximumCredits);
        nextSample = Available == 0 ? Environment.TickCount64 + 250 : 0;
    }

    internal void Consume() => Available--;

    internal void DiscardUnused()
    {
        if (Available > 0)
        {
            Available = 0;
            nextSample = Environment.TickCount64 + 250;
        }
    }
}
