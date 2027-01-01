using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;

namespace OrderPro.Modules.MarketingIntel.Application.PublicApi;

[ModulePublicApi(typeof(IMarketingSegmentAudienceApi))]
internal sealed class MarketingSegmentAudienceApi(ISender sender, IMarketingIntelCaller caller) : IMarketingSegmentAudienceApi
{
    public Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(Guid segmentId, CancellationToken cancellationToken) =>
        !caller.IsAuthenticated
            ? Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(Error.Unauthorized("MarketingIntel.Unauthorized", "Authentication required.")))
            : sender.Send(new ListSegmentMembersQuery(segmentId), cancellationToken);
}