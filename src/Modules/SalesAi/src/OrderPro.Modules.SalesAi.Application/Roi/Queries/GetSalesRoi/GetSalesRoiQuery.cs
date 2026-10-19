using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Roi.Queries.GetSalesRoi;

public sealed record GetSalesRoiQuery : IQuery<SalesRoi>;
