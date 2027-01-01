using OrderPro.Modules.MarketingIntel.Application.Segments.Queries;
using OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegment;

internal sealed class GetAdminSegmentQueryHandler(
    ISegmentsQueryRepository queries,
    IUserDirectoryClient users) : IQueryHandler<GetAdminSegmentQuery, AdminSegmentResponse>
{
    public async Task<Result<AdminSegmentResponse>> Handle(
        GetAdminSegmentQuery request,
        CancellationToken cancellationToken)
    {
        GetAdminSegmentRow? row = await queries.GetAdminSegmentAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<AdminSegmentResponse>(MarketingIntelErrors.NotFound);
        }

        NamedRef? owner = null;
        if (row.OwnerId is Guid ownerId)
        {
            IReadOnlyDictionary<Guid, string> names = await users.GetUserNamesAsync([ownerId], cancellationToken);
            names.TryGetValue(ownerId, out string? name);
            owner = new NamedRef(ownerId, name ?? string.Empty);
        }

        return new AdminSegmentResponse(
            row.Id,
            row.Name,
            row.Description,
            owner,
            row.Version,
            row.RuleJson,
            row.IsActive,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }
}
