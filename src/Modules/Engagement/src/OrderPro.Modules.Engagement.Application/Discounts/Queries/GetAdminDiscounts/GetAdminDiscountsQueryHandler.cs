


using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Domain.Discounts;

using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(
    IDiscountAdminQueryRepository queries,
    IDateTimeProvider clock,
    IDiscountAudienceDirectory directory,
    IPricingClient pricing)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<GetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<GetAdminDiscountsResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        var filter = new DiscountAdminPageFilter(term, request.Category?.ToString(), request.IsActive,
            request.ActiveFromUtc, request.ActiveToUtc, request.VendorId, clock.UtcNow,
            string.IsNullOrWhiteSpace(request.PlanStatus) ? null : request.PlanStatus.Trim(),
            request.SortBy, request.SortDirection);
        bool volume = request.Category == DiscountCategory.Volume;
        Guid[]? matchIds = null;
        if (volume && request.CustomerCode is not null)
        {
            if (string.IsNullOrWhiteSpace(request.CustomerCode))
            {
                return new PaginatedResult<GetAdminDiscountsResponse>([], page, pageSize, 0);
            }
            Guid[] ids = await queries.GetCandidateIdsAsync(filter, cancellationToken);
            DiscountScope[] candidates = await queries.LoadScopesAsync(ids, cancellationToken);
            IReadOnlyDictionary<Guid, int> matches = await directory.CountAsync(candidates, request.CustomerCode.Trim(), cancellationToken);
            matchIds = matches.Keys.ToArray();
        }
        (int totalCount, IReadOnlyList<GetAdminDiscountsDataRow> rows) = await queries.GetPageAsync(
            filter, page, pageSize, matchIds, cancellationToken);
        var items = rows.Select(DiscountAdminMapping.ToResponse).ToList();
        if (volume && rows.Count > 0)
        {
            DiscountAdminScopeSummary[] scopes = await queries.LoadSummariesAsync(
                rows.Select(x => x.Id), cancellationToken);
            Dictionary<Guid, DiscountAdminScopeSummary> byId = scopes.ToDictionary(x => x.Id);
            IReadOnlyList<VendorLookupDto> vendors = await pricing.GetVendorsAsync(scopes.SelectMany(x => x.Vendors).Distinct().ToArray(), cancellationToken);
            var names = vendors.ToDictionary(x => x.Id, x => x.Name);
            items = items.Select((item, index) =>
            {
                DiscountAdminScopeSummary scope = byId[item.Id];
                return item with
                {
                    VendorName = scope.Vendors.Length == 0 ? null :
                        string.Join("، ", scope.Vendors.Select(id => names.GetValueOrDefault(id) ?? "—")),
                    IsPublic = scope.IsPublic,
                    PlanStatus = rows[index].PlanStatus
                };
            }).ToList();
        }
        return new PaginatedResult<GetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}
