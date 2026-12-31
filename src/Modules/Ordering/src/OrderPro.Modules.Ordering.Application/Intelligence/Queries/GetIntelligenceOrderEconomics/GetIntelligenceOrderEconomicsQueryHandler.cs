using OrderPro.Modules.Ordering.Application.Intelligence.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrderEconomics;

internal sealed class GetIntelligenceOrderEconomicsQueryHandler(IIntelligenceQueryRepository repository)
    : IQueryHandler<GetIntelligenceOrderEconomicsQuery, IntelligenceOrderEconomicsResponse>
{
    public async Task<Result<IntelligenceOrderEconomicsResponse>> Handle(
        GetIntelligenceOrderEconomicsQuery request,
        CancellationToken cancellationToken)
    {

        IntelligenceOrderEconomicsResponse? row = await repository.GetIntelligenceOrderEconomicsAsync(request.OrderId, cancellationToken);

        return row is null
            ? Result.Failure<IntelligenceOrderEconomicsResponse>(OrderErrors.NotFound(request.OrderId))
            : row;
    }
}
