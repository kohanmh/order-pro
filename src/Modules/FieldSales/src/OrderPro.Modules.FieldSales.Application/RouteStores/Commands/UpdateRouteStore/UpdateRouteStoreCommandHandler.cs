using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.RouteStores.Commands.Shared;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.UpdateRouteStore;

internal sealed class UpdateRouteStoreCommandHandler(
    ISalesRouteCommandRepository routes,
    IRouteStoreCommandRepository stores,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateRouteStoreCommand, RouteStoreResponse>
{
    public async Task<Result<RouteStoreResponse>> Handle(
        UpdateRouteStoreCommand request,
        CancellationToken cancellationToken)
    {
        RouteStore? store = await stores.GetByIdAsync(request.RouteStoreId, cancellationToken);
        if (store is null)
        {
            return Result.Failure<RouteStoreResponse>(SalesRouteErrors.RouteStoreNotFound(request.RouteStoreId));
        }

        if (!await routes.ExistsAsync(request.RouteId, cancellationToken))
        {
            return Result.Failure<RouteStoreResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        Result membership = store.ConfigureMembership(request.RouteId, request.StoreId, request.Sequence);
        if (membership.IsFailure)
        {
            return Result.Failure<RouteStoreResponse>(membership.Error);
        }

        Result trusted = store.ConfigureTrustedStore(
            request.CustomerId,
            request.Latitude,
            request.Longitude,
            request.NfcTagUid,
            request.QrCode);
        if (trusted.IsFailure)
        {
            return Result.Failure<RouteStoreResponse>(trusted.Error);
        }

        store.ConfigureAvailability(request.IsActive, request.StoreIsActive);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<RouteStoreResponse>(save.Error) : RouteStoreMapper.Map(store);
    }
}
