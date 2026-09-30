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
    DateTime UpdatedAtUtc);

public sealed record ListMobileConsentsQuery(Guid UserId) : IQuery<IReadOnlyList<MobileConsentResponse>>;

internal sealed class ListMobileConsentsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListMobileConsentsQuery, IReadOnlyList<MobileConsentResponse>>
{
    public async Task<Result<IReadOnlyList<MobileConsentResponse>>> Handle(
        ListMobileConsentsQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ConsentRecord> rows = await store.ListConsentsForUserAsync(request.UserId, cancellationToken);
        return rows
            .GroupBy(item => item.Channel)
            .Select(group => group.OrderByDescending(item => item.RecordedAtUtc).First())
            .Select(item => new MobileConsentResponse(
                item.Id,
                item.Purpose.ToString().ToLowerInvariant(),
                item.Channel.ToString().ToLowerInvariant(),
                item.Decision == ConsentDecision.Granted ? "granted" : "revoked",
                null,
                item.RecordedAtUtc))
            .ToArray();
    }
}
