using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicy;

internal sealed class GetSalesPolicyQueryHandler(IGetSalesPolicyQueryRepository repository)
    : IQueryHandler<GetSalesPolicyQuery, SalesPolicyResponse>
{
    public async Task<Result<SalesPolicyResponse>> Handle(
        GetSalesPolicyQuery request,
        CancellationToken cancellationToken)
    {
        SalesPolicyResponse? row = await repository.ReadAsync(request, cancellationToken);
        return row is null
            ? Result.Failure<SalesPolicyResponse>(SalesAiErrors.NotFound)
            : row;
    }
}
