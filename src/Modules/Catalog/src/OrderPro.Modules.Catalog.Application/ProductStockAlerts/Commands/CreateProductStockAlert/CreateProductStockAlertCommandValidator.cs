using FluentValidation;

namespace OrderPro.Modules.Catalog.Application.ProductStockAlerts.Commands.CreateProductStockAlert;

internal sealed class CreateProductStockAlertCommandValidator : AbstractValidator<CreateProductStockAlertCommand>
{
    public CreateProductStockAlertCommandValidator()
    {
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.CustomerId).NotEmpty();
        RuleFor(command => command.StoreId).NotEmpty();
        RuleFor(command => command.VendorProductId).NotEmpty();
    }
}
