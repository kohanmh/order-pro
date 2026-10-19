using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.DispatchVisitOutreach;

public sealed record DispatchVisitOutreachCommand(Guid Id) : ICommand;
