using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Commands;

public sealed record RecomputeRfmCommand : ICommand<int>;
