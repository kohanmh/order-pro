using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

internal sealed class GetSalesRoiQueryHandler(ISalesAiRepository store) : IQueryHandler<GetSalesRoiQuery, SalesRoi>
{
    public async Task<Result<SalesRoi>> Handle(GetSalesRoiQuery request, CancellationToken cancellationToken) =>
        await store.GetRoiAsync(cancellationToken);
}
