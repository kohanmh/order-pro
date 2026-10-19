using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Update;

internal sealed class UpdateScheduleExceptionCommandValidator : AbstractValidator<UpdateScheduleExceptionCommand>
{
    public UpdateScheduleExceptionCommandValidator()
    {
        RuleFor(x => x.ExceptionId).NotEmpty();
        RuleFor(x => x.Action).NotEmpty().MaximumLength(10);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}
