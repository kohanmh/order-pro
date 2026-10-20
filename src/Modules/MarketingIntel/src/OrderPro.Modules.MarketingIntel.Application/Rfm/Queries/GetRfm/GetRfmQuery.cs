using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;

public sealed record GetRfmQuery(Guid Id) : IQuery<RfmResponse>;
