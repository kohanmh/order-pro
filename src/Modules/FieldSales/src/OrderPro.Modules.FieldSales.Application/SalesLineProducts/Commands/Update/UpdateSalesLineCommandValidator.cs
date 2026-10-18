using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Update;

internal sealed class UpdateSalesLineCommandValidator : AbstractValidator<UpdateSalesLineCommand>
{
    public UpdateSalesLineCommandValidator()
    {
        RuleFor(x => x.SalesLineId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}
