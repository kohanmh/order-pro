using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Create;

internal sealed class CreateScheduleExceptionCommandValidator : AbstractValidator<CreateScheduleExceptionCommand>
{
    public CreateScheduleExceptionCommandValidator()
    {
        RuleFor(x => x.Action).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}
