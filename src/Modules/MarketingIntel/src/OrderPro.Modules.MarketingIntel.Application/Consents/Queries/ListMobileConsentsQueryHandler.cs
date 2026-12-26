using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries;


internal sealed class ListMobileConsentsQueryHandler(IDbConnectionFactory dbConnectionFactory)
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
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.Id,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.RecordedAtUtc
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE c.UserId = @UserId
            ORDER BY c.RecordedAtUtc DESC;
            """;

        List<ConsentRow> rows = (await connection.QueryAsync<ConsentRow>(
            new CommandDefinition(sql, new { request.UserId }, cancellationToken: cancellationToken))).AsList();

        var latest = rows
            .Select(TryMap)
            .Where(item => item is not null)
            .Select(item => item!)
            .GroupBy(item => (item.Purpose, item.Channel))
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(item => item.RecordedAtUtc).First());

        List<MobileConsentResponse> items = [];
        foreach ((ConsentPurpose purpose, IntelChannel channel, bool locked) in Catalog)
        {
            if (latest.TryGetValue((purpose, channel), out ConsentSnapshot? match)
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

        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items
            .Where(item =>
                item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Purpose.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Channel.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Status.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static MobileConsentResponse Map(ConsentSnapshot item, bool locked) =>
        new(
            item.Id,
            item.Purpose.ToString().ToLowerInvariant(),
            item.Channel.ToString().ToLowerInvariant(),
            item.Decision == ConsentDecision.Granted ? "granted" : "revoked",
            null,
            item.RecordedAtUtc,
            locked);

    private static ConsentSnapshot? TryMap(ConsentRow row)
    {
        if (!Enum.TryParse(row.Purpose, ignoreCase: true, out ConsentPurpose purpose)
            || !Enum.TryParse(row.Channel, ignoreCase: true, out IntelChannel channel)
            || !Enum.TryParse(row.Decision, ignoreCase: true, out ConsentDecision decision))
        {
            return null;
        }

        return new ConsentSnapshot(row.Id, purpose, channel, decision, row.RecordedAtUtc);
    }

    private sealed record ConsentRow(
        Guid Id,
        string Purpose,
        string Channel,
        string Decision,
        DateTime RecordedAtUtc);

    private sealed record ConsentSnapshot(
        Guid Id,
        ConsentPurpose Purpose,
        IntelChannel Channel,
        ConsentDecision Decision,
        DateTime RecordedAtUtc);
}
