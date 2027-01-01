using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Policies;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

internal sealed class GetSalesPoliciesQueryHandler(IGetSalesPoliciesQueryRepository repository)
    : IQueryHandler<GetSalesPoliciesQuery, PaginatedResult<SalesPolicyItemResponse>>
{
    public async Task<Result<PaginatedResult<SalesPolicyItemResponse>>> Handle(
        GetSalesPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, List<GetSalesPoliciesRow> rows) = await repository.ReadAsync(page, pageSize, term, cancellationToken);

        List<SalesPolicyItemResponse> items =
        [
            .. rows.Select(static row =>
            {
                SalesPolicyRules rules = SalesPolicyRulesParser.Parse(row.RuleJson);
                return new SalesPolicyItemResponse(
                    row.Id,
                    row.Name,
                    row.RuleJson,
                    row.IsActive,
                    rules.MaxDiscountPercent ?? row.MaxDiscountPercent,
                    rules.MaxOffersPerDay ?? row.MaxOffersPerDay,
                    row.AllowCreditOffer);
            })
        ];

        return new PaginatedResult<SalesPolicyItemResponse>(items, page, pageSize, totalCount);
    }


}
