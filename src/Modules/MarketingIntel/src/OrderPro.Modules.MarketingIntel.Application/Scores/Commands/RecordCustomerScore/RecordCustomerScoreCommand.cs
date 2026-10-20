using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Scores.Commands.RecordCustomerScore;

public sealed record RecordCustomerScoreCommand(Guid UserId, string ScoreName, decimal Value) : ICommand<Guid>;
