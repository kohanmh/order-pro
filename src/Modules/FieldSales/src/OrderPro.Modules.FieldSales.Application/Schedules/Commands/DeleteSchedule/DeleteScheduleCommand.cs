using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Schedules.Commands;

public enum DeleteScheduleKind
{
    Schedule,
    Exception,
    Visit,
}

public sealed record DeleteScheduleCommand(Guid Id, DeleteScheduleKind Kind) : ICommand;
