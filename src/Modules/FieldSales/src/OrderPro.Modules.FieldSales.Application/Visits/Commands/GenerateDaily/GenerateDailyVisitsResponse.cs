namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

public sealed record GenerateDailyVisitsResponse(
    IReadOnlyList<GenerateDailyVisitsDayResult> Days,
    int Planned,
    int Created,
    int Existing);
