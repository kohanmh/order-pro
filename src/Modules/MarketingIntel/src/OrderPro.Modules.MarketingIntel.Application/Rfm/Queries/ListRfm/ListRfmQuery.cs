using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;

public sealed record ListRfmQuery : IQuery<IReadOnlyList<ListedRfm>>;
