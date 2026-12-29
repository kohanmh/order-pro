using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProduct;

internal sealed class GetIntelligenceProductQueryHandler(IIntelligenceProductQueryRepository repository)
    : IQueryHandler<GetIntelligenceProductQuery, IntelligenceProductResponse>
{
    public async Task<Result<IntelligenceProductResponse>> Handle(
        GetIntelligenceProductQuery request,
        CancellationToken cancellationToken)
    {

        IntelligenceProductResponse? row = await repository.GetIntelligenceProductAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<IntelligenceProductResponse>(ProductErrors.NotFound(request.Id));
        }

        return row;
    }
}
