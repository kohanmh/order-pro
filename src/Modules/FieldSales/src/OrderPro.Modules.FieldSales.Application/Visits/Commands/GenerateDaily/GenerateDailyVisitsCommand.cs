using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

public sealed record GenerateDailyVisitsCommand(DateOnly? Day, int? DaysAhead)
    : ICommand<GenerateDailyVisitsResponse>;
