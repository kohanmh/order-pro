using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Queries;

public sealed record MobileConsentResponse(
    Guid Id,
    string Purpose,
    string Channel,
    string Status,
    Guid? CustomerId,
    DateTime UpdatedAtUtc,
    bool Locked);

public sealed record ListMobileConsentsQuery(Guid UserId) : IQuery<IReadOnlyList<MobileConsentResponse>>;

internal sealed class ListMobileConsentsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListMobileConsentsQuery, IReadOnlyList<MobileConsentResponse>>
{
    private static readonly (ConsentPurpose Purpose, IntelChannel Channel, bool Locked)[] Catalog =
    [
        (ConsentPurpose.Marketing, IntelChannel.Sms, false),
        (ConsentPurpose.Marketing, IntelChannel.Push, false),
        (ConsentPurpose.Personalization, IntelChannel.Web, false),
        (ConsentPurpose.Analytics, IntelChannel.Web, false),
        (ConsentPurpose.Transactional, IntelChannel.Web, true)
    ];

    public async Task<Result<IReadOnlyList<MobileConsentResponse>>> Handle(
        ListMobileConsentsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConsentRecord> rows = await store.ListConsentsForUserAsync(request.UserId, cancellationToken);
        var latest = rows
            .GroupBy(item => (item.Purpose, item.Channel))
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(item => item.RecordedAtUtc).First());

        List<MobileConsentResponse> items = [];
        foreach ((ConsentPurpose purpose, IntelChannel channel, bool locked) in Catalog)
        {
            if (latest.TryGetValue((purpose, channel), out ConsentRecord? match)
                && purpose != ConsentPurpose.Transactional)
            {
                items.Add(Map(match, locked: false));
                continue;
            }

            items.Add(new MobileConsentResponse(
                match?.Id ?? Guid.Empty,
                purpose.ToString().ToLowerInvariant(),
                channel.ToString().ToLowerInvariant(),
                purpose == ConsentPurpose.Transactional ? "granted" : "revoked",
                null,
                match?.RecordedAtUtc ?? DateTime.MinValue,
                locked));
        }

        return items;
    }

    private static MobileConsentResponse Map(ConsentRecord item, bool locked) =>
        new(
            item.Id,
            item.Purpose.ToString().ToLowerInvariant(),
            item.Channel.ToString().ToLowerInvariant(),
            item.Decision == ConsentDecision.Granted ? "granted" : "revoked",
            null,
            item.RecordedAtUtc,
            locked);
}
