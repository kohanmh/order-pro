namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class VolumeTierSelector
{
    /// <summary>
    /// Highest eligible TierOrder wins. Reward size and purchase totals are not
    /// compared across tiers. Invalid packaging that can change the winner
    /// leaves the scheme unresolved.
    /// </summary>
    public static VolumeTierEligibility? SelectWinner(IEnumerable<VolumeTierEligibility> evaluations)
    {
        VolumeTierEligibility[] rows = [.. evaluations];
        if (rows.Any(item => item.ReasonCodes.Contains("InvalidPackaging")))
        {
            VolumeTierEligibility? highestEligible = rows
                .Where(item => item.IsEligible)
                .OrderByDescending(item => item.TierOrder)
                .ThenBy(item => item.TierId)
                .FirstOrDefault();
            int invalidOrder = rows
                .Where(item => item.ReasonCodes.Contains("InvalidPackaging"))
                .Max(item => item.TierOrder);
            if (highestEligible is null || invalidOrder >= highestEligible.TierOrder)
            {
                return null;
            }
        }

        return rows
            .Where(item => item.IsEligible)
            .OrderByDescending(item => item.TierOrder)
            .ThenBy(item => item.TierId)
            .FirstOrDefault();
    }
}
