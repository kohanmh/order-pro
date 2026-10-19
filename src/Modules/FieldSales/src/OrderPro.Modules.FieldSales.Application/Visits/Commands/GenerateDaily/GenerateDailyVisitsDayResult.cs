namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

public sealed record GenerateDailyVisitsDayResult(DateOnly Day, int Planned, int Created, int Existing);
