using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

internal sealed class GetSalesRoiQueryHandler(IGetSalesRoiQueryRepository repository) : IQueryHandler<GetSalesRoiQuery, SalesRoi>
{
    public async Task<Result<SalesRoi>> Handle(GetSalesRoiQuery request, CancellationToken cancellationToken) =>
        await repository.ReadAsync(request, cancellationToken);
}
