using MediatR;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.ListSegmentMembers;
using OrderPro.Modules.MarketingIntel.PublicApi.Segments;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.PublicApi;

internal sealed class MarketingSegmentAudienceApi(ISender sender, IHttpContextAccessor context) : IMarketingSegmentAudienceApi
{
    public Task<Result<IReadOnlyList<Guid>>> GetSegmentUserIdsAsync(Guid segmentId, CancellationToken cancellationToken) =>
        context.HttpContext?.User.Identity?.IsAuthenticated != true
            ? Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(Error.Unauthorized("MarketingIntel.Unauthorized", "Authentication required.")))
            : sender.Send(new ListSegmentMembersQuery(segmentId), cancellationToken);
}