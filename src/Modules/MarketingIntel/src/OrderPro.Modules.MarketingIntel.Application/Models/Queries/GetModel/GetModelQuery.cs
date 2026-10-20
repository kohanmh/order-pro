using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;

public sealed record GetModelQuery(Guid Id) : IQuery<ModelResponse>;
