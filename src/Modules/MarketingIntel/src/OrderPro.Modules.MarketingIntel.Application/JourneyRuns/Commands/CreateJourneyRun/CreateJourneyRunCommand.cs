using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.CreateJourneyRun;

public sealed record CreateJourneyRunCommand(
    Guid JourneyId,
    Guid UserId,
    Guid? CustomerId = null,
    string? ContextJson = null,
    DateTime? WaitUntilUtc = null) : ICommand<Guid>;
