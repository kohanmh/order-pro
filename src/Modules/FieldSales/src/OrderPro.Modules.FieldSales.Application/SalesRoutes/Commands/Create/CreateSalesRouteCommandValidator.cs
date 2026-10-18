using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Create;

internal sealed class CreateSalesRouteCommandValidator : AbstractValidator<CreateSalesRouteCommand>
{
    public CreateSalesRouteCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
    }
}

