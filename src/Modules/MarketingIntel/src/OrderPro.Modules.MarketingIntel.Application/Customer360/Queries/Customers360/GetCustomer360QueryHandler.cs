using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.Modules.MarketingIntel.Application.Scores.Queries;
using OrderPro.Modules.MarketingIntel.Application.Events.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;

namespace OrderPro.Modules.MarketingIntel.Application.Customer360.Queries.Customers360;

internal sealed class GetCustomer360QueryHandler(
    IEventsQueryRepository eventQueries,
    IConsentsQueryRepository consentQueries,
    IScoresQueryRepository scoreQueries,
    ISegmentMembershipsQueryRepository membershipQueries,
    IUserDirectoryClient users) : IQueryHandler<GetCustomer360Query, Customer360>
{
    public async Task<Result<Customer360>> Handle(GetCustomer360Query request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<Customer360>(MarketingIntelErrors.Invalid);
        }

        IReadOnlyList<Customer360Event> events = await eventQueries.ListEventsForUserAsync(request.UserId, 50, cancellationToken);
        IReadOnlyList<ListConsentsRow> consents = await consentQueries.ListConsentsForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<ListedScore> scores = await scoreQueries.ListScoresForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<Guid> segments = await membershipQueries.ListSegmentIdsForUserAsync(request.UserId, cancellationToken);
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            [.. consents.Select(item => item.UserId).Where(id => id is Guid value && value != Guid.Empty).Select(id => id!.Value).Distinct()],
            cancellationToken);
        return new Customer360(
            events,
            consents.Select(item => new ListedConsent(
                item.Id,
                ListConsentsQueryHandler.NamedOrNull(item.UserId, userNames),
                item.Destination,
                item.Purpose,
                item.Channel,
                item.Decision,
                item.RecordedAtUtc,
                item.GrantedAtUtc,
                item.RevokedAtUtc)).ToArray(),
            scores,
            segments);
    }
}
