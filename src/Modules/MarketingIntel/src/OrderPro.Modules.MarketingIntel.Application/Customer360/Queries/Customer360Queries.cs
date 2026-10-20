using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries;

public sealed record ListedScore(string ScoreName, decimal Value, DateTime ComputedAtUtc);
public sealed record Customer360Event(Guid Id, string Name, Guid? CustomerId, Guid? UserId, DateTime OccurredAtUtc);
public sealed record Customer360(IReadOnlyList<Customer360Event> Events, IReadOnlyList<ListedConsent> Consents, IReadOnlyList<ListedScore> Scores, IReadOnlyList<Guid> SegmentIds);
public sealed record GetCustomer360Query(Guid UserId) : IQuery<Customer360>;

internal sealed class GetCustomer360QueryHandler(
    IMarketingIntelRepository store,
    IUserDirectoryClient users) : IQueryHandler<GetCustomer360Query, Customer360>
{
    public async Task<Result<Customer360>> Handle(GetCustomer360Query request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<Customer360>(MarketingIntelErrors.Invalid);
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsForUserAsync(request.UserId, 50, cancellationToken);
        IReadOnlyList<ConsentRecord> consents = await store.ListConsentsForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListScoresForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<Guid> segments = await store.ListSegmentIdsForUserAsync(request.UserId, cancellationToken);
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. consents.Select(item => item.UserId).Where(id => id is Guid value && value != Guid.Empty).Select(id => id!.Value).Distinct()],
            cancellationToken);
        return new Customer360(
            events.Select(item => new Customer360Event(item.Id, item.Name, item.CustomerId, item.UserId, item.OccurredAtUtc)).ToArray(),
            consents.Select(item => new ListedConsent(
                item.Id,
                ListConsentsQueryHandler.NamedOrNull(item.UserId, userNames),
                item.Destination,
                item.Purpose.ToString(),
                item.Channel.ToString(),
                item.Decision.ToString(),
                item.RecordedAtUtc,
                item.GrantedAtUtc,
                item.RevokedAtUtc)).ToArray(),
            scores.Select(item => new ListedScore(item.ScoreName, item.Value, item.ComputedAtUtc)).ToArray(),
            segments);
    }
}
