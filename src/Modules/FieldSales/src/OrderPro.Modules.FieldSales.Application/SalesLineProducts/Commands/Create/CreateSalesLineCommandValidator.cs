using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Create;

internal sealed class CreateSalesLineCommandValidator : AbstractValidator<CreateSalesLineCommand>
{
    public CreateSalesLineCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}
