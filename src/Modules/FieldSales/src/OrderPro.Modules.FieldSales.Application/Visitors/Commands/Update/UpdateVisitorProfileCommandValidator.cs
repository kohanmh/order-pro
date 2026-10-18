using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.UpdateVisitor;

internal sealed class UpdateVisitorProfileCommandValidator : AbstractValidator<UpdateVisitorProfileCommand>
{
    public UpdateVisitorProfileCommandValidator()
    {
        RuleFor(x => x.VisitorId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
