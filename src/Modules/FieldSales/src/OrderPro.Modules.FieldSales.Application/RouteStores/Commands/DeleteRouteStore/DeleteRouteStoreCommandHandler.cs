using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.DeleteRouteStore;

internal sealed class DeleteRouteStoreCommandHandler(
    IRouteStoreCommandRepository stores,
    IUnitOfWork unitOfWork) : ICommandHandler<DeleteRouteStoreCommand>
{
    public async Task<Result> Handle(DeleteRouteStoreCommand request, CancellationToken cancellationToken)
    {
        RouteStore? store = await stores.GetByIdAsync(request.Id, cancellationToken);
        if (store is null)
        {
            return Result.Failure(SalesRouteErrors.RouteStoreNotFound(request.Id));
        }

        stores.Delete(store);
        return await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);
    }
}
