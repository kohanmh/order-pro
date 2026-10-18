using FluentValidation;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.DeleteRouteStore;

internal sealed class DeleteRouteStoreCommandValidator : AbstractValidator<DeleteRouteStoreCommand>
{
    public DeleteRouteStoreCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
