using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;

internal sealed class ListSegmentMembersQueryHandler(ISegmentMembershipsQueryRepository queries)
    : IQueryHandler<ListSegmentMembersQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(
        ListSegmentMembersQuery request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid>? userIds = await queries.ListSegmentMembersAsync(request.SegmentId, cancellationToken);
        if (userIds is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(MarketingIntelErrors.NotFound);
        }

        return Result.Success(userIds);
    }
}
