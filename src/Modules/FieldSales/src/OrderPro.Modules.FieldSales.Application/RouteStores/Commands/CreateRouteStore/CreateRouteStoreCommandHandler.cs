using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Application.RouteStores.Commands.Shared;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores.Commands.CreateRouteStore;

internal sealed class CreateRouteStoreCommandHandler(
    ISalesRouteCommandRepository routes,
    IRouteStoreCommandRepository stores,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateRouteStoreCommand, RouteStoreResponse>
{
    public async Task<Result<RouteStoreResponse>> Handle(
        CreateRouteStoreCommand request,
        CancellationToken cancellationToken)
    {
        if (!await routes.ExistsAsync(request.RouteId, cancellationToken))
        {
            return Result.Failure<RouteStoreResponse>(SalesRouteErrors.NotFound(request.RouteId));
        }

        Result<RouteStore> create = RouteStore.Create(request.RouteId, request.StoreId, request.Sequence);
        if (create.IsFailure)
        {
            return Result.Failure<RouteStoreResponse>(create.Error);
        }

        RouteStore store = create.Value;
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
        stores.Add(store);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<RouteStoreResponse>(save.Error) : RouteStoreMapper.Map(store);
    }
}
