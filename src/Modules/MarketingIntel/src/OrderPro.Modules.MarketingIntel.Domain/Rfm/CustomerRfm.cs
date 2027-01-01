using OrderPro.BuildingBlocks.Domain;

using OrderPro.Modules.MarketingIntel.Domain.CustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Domain.Rfm;

public sealed class CustomerRfm : Entity<Guid>
{
    private CustomerRfm()
    {
    }

    private CustomerRfm(Guid id) : base(id)
    {
    }

    public Guid CustomerId { get; private set; }
    public Guid? UserId { get; private set; }
    public int RecencyDays { get; private set; }
    public int Frequency { get; private set; }
    public decimal Monetary { get; private set; }
    public int RScore { get; private set; }
    public int FScore { get; private set; }
    public int MScore { get; private set; }
    public string SegmentLabel { get; private set; } = string.Empty;
    public DateTime ComputedAtUtc { get; private set; }

    public static CustomerRfm Create(
        Guid customerId,
        Guid? userId,
        int recencyDays,
        int frequency,
        decimal monetary,
        int rScore,
        int fScore,
        int mScore,
        string segmentLabel,
        DateTime now) =>
        new CustomerRfm(Guid.NewGuid())
        {
            CustomerId = customerId,
            UserId = CustomerEvent.EmptyToNull(userId),
            RecencyDays = recencyDays,
            Frequency = frequency,
            Monetary = monetary,
            RScore = rScore,
            FScore = fScore,
            MScore = mScore,
            SegmentLabel = CustomerEvent.Trim(segmentLabel, 32),
            ComputedAtUtc = now
        };
}
