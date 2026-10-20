using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Commands.UpdateJourneyRun;

public sealed record UpdateJourneyRunCommand(
    Guid Id,
    string? Step,
    DateTime? WaitUntilUtc,
    string? ContextJson,
    Guid? CustomerId) : ICommand;
