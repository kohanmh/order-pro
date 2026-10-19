using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Commands.Update;

internal sealed class UpdateSalesRouteCommandValidator : AbstractValidator<UpdateSalesRouteCommand>
{
    public UpdateSalesRouteCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

