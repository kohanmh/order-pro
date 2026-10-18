using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.UpdateRouteStore;

internal sealed class UpdateRouteStoreCommandValidator : AbstractValidator<UpdateRouteStoreCommand>
{
    public UpdateRouteStoreCommandValidator()
    {
        RuleFor(x => x.RouteStoreId).NotEmpty();
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}
