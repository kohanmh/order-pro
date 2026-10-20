namespace OrderPro.Modules.MarketingIntel.Domain.Rfm;

public static class RfmScoring
{
    public const int WindowDays = 365;

    public static IReadOnlyList<CustomerRfm> Compute(IReadOnlyList<RfmOrderStat> stats, DateTime now)
    {
        if (stats.Count == 0)
        {
            return [];
        }

        decimal[] recency = new decimal[stats.Count];
        decimal[] frequency = new decimal[stats.Count];
        decimal[] monetary = new decimal[stats.Count];
        for (int i = 0; i < stats.Count; i++)
        {
            RfmOrderStat row = stats[i];
            recency[i] = RecencyDays(row.LastOrderAtUtc, now);
            frequency[i] = row.Frequency;
            monetary[i] = row.MonetaryMinorUnits / 100m;
        }

        int[] rScores = QuintileScores(recency, higherIsBetter: false);
        int[] fScores = QuintileScores(frequency, higherIsBetter: true);
        int[] mScores = QuintileScores(monetary, higherIsBetter: true);
        var rows = new CustomerRfm[stats.Count];
        for (int i = 0; i < stats.Count; i++)
        {
            int recencyDays = (int)recency[i];
            int freq = stats[i].Frequency;
            rows[i] = CustomerRfm.Create(
                stats[i].CustomerId,
                stats[i].UserId,
                recencyDays,
                freq,
                monetary[i],
                rScores[i],
                fScores[i],
                mScores[i],
                SegmentLabel(rScores[i], fScores[i], mScores[i], freq),
                now);
        }

        return rows;
    }

    public static string SegmentLabel(int rScore, int fScore, int mScore, int frequency)
    {
        if (frequency <= 1 && rScore >= 4)
        {
            return "New";
        }

        if (rScore >= 4 && fScore >= 4 && mScore >= 4)
        {
            return "Champions";
        }

        if (fScore >= 3 && rScore >= 3)
        {
            return "Loyal";
        }

        if (rScore <= 2 && fScore >= 3)
        {
            return "AtRisk";
        }

        if (rScore <= 2 && fScore <= 2)
        {
            return "Hibernating";
        }

        if (mScore >= 4)
        {
            return "BigSpenders";
        }

        return "Potential";
    }

    public static int RecencyDays(DateTime? lastOrderAtUtc, DateTime now)
    {
        if (lastOrderAtUtc is not DateTime last)
        {
            return 366;
        }

        int days = (int)(now.Date - last.Date).TotalDays;
        return days < 0 ? 0 : days;
    }

    private static int[] QuintileScores(decimal[] values, bool higherIsBetter)
    {
        int n = values.Length;
        int[] scores = new int[n];
        if (n == 0)
        {
            return scores;
        }

        (decimal value, int index)[] ranked = higherIsBetter
            ? values.Select((value, index) => (value, index)).OrderByDescending(item => item.value).ThenBy(item => item.index).ToArray()
            : values.Select((value, index) => (value, index)).OrderBy(item => item.value).ThenBy(item => item.index).ToArray();
        for (int idx = 0; idx < n; idx++)
        {
            int score = (int)((n - idx) / (decimal)n * 5m);
            if (score < 1)
            {
                score = 1;
            }

            if (score > 5)
            {
                score = 5;
            }

            scores[ranked[idx].index] = score;
        }

        return scores;
    }
}
