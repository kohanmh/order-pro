using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visits.Commands.GenerateDaily;

internal sealed class GenerateDailyVisitsCommandValidator : AbstractValidator<GenerateDailyVisitsCommand>
{
    public GenerateDailyVisitsCommandValidator()
    {
        RuleFor(x => x.DaysAhead)
            .InclusiveBetween(1, 14)
            .When(x => x.DaysAhead.HasValue);
    }
}
