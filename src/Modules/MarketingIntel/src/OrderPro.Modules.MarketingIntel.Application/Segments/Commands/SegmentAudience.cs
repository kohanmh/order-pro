using OrderPro.Modules.MarketingIntel.Application.Abstractions.Ordering;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands;

internal static class SegmentAudience
{
    public static async Task<(IReadOnlyDictionary<Guid, int> ByCustomer, IReadOnlyDictionary<Guid, int> ByUser)>
        LoadOrderCountsAsync(
            IOrderStatsClient orderStats,
            IReadOnlyList<CustomerEvent> events,
            IReadOnlyList<CustomerRfm> rfm,
            string ruleJson,
            CancellationToken cancellationToken)
    {
        int days = SegmentRuleEvaluator.ExtractOrderCountDays(ruleJson);
        Guid[] customerIds =
        [
            .. events.Where(item => item.CustomerId is Guid).Select(item => item.CustomerId!.Value),
            .. rfm.Select(item => item.CustomerId)
        ];
        IReadOnlyList<IntelOrderCountDto> rows = await orderStats.CountAsync(customerIds, days, cancellationToken);
        var byCustomer = rows
            .GroupBy(item => item.CustomerId)
            .ToDictionary(group => group.Key, group => group.First().Count);
        var byUser = new Dictionary<Guid, int>();
        foreach (CustomerRfm item in rfm)
        {
            if (item.UserId is Guid user && byCustomer.TryGetValue(item.CustomerId, out int count))
            {
                byUser[user] = count;
            }
        }

        foreach (CustomerEvent item in events)
        {
            if (item.UserId is Guid user
                && item.CustomerId is Guid customer
                && byCustomer.TryGetValue(customer, out int count))
            {
                byUser[user] = count;
            }
        }

        return (byCustomer, byUser);
    }
}
