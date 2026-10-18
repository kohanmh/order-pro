using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.CreateRouteStore;

internal sealed class CreateRouteStoreCommandValidator : AbstractValidator<CreateRouteStoreCommand>
{
    public CreateRouteStoreCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}
