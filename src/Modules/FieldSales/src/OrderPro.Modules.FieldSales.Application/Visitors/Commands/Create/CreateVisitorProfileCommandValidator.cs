using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.Create;

internal sealed class CreateVisitorProfileCommandValidator : AbstractValidator<CreateVisitorProfileCommand>
{
    public CreateVisitorProfileCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}
