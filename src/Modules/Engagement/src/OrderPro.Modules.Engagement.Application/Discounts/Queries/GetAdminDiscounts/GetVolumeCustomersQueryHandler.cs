


using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetVolumeCustomersQueryHandler(IDiscountAdminQueryRepository queries, IDiscountAudienceDirectory directory)
    : IQueryHandler<GetVolumeCustomersQuery, AudienceMember[]>
{
    public async Task<Result<AudienceMember[]>> Handle(GetVolumeCustomersQuery request, CancellationToken cancellationToken)
    {
        if (request.DiscountId is not Guid id)
        {
            if (string.IsNullOrWhiteSpace(request.Code))
            {
                return Array.Empty<AudienceMember>();
            }

            return (await directory.SearchAsync(new DiscountScope(Guid.Empty, [], [], [], []),
                request.Code.Trim(), "", 0, 2, cancellationToken)).ToArray();
        }

        if (!await queries.IsVolumeAsync(id, cancellationToken))
        {
            return Result.Failure<AudienceMember[]>(DiscountErrors.NotFound(id));
        }

        DiscountScope[] scopes = await queries.LoadScopesAsync([id], cancellationToken);
        return (await directory.SearchAsync(scopes.Single(), null, request.Search?.Trim() ?? "",
            (Math.Clamp(request.Page, 1, 10000000) - 1) * 25, 26, cancellationToken)).ToArray();
    }
}
