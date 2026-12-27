namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class VolumeTierSelector
{
    /// <summary>
    /// Highest eligible TierOrder wins. Raw quantity, carton, amount, and reward
    /// values are not comparable across mixed bases.
    /// </summary>
    public static VolumeTierEligibility? SelectWinner(IEnumerable<VolumeTierEligibility> evaluations)
    {
        VolumeTierEligibility[] rows = [.. evaluations];
        if (rows.Any(item => item.ReasonCode == "InvalidPackaging"))
        {
            return null;
        }

        return rows
            .Where(item => item.IsEligible)
            .OrderByDescending(item => item.TierOrder)
            .ThenBy(item => item.TierId)
            .FirstOrDefault();
    }
}
