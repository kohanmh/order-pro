using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesLineProducts.Commands.Replace;

internal sealed class ReplaceSalesLineProductsCommandValidator : AbstractValidator<ReplaceSalesLineProductsCommand>
{
    public ReplaceSalesLineProductsCommandValidator()
    {
        RuleFor(x => x.SalesLineId).NotEmpty();
        RuleFor(x => x.ProductIds).NotNull();
    }
}
