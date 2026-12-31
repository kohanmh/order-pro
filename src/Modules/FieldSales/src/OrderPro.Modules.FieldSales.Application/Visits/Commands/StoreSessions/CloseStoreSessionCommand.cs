using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.StoreSessions;

public sealed record CloseStoreSessionCommand(string Handle) : ICommand;
