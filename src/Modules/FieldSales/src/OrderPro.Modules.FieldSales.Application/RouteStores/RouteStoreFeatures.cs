using System.Data.Common;
using Dapper;
using FluentValidation;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Application.RouteStores;

public sealed record RouteStoreResponse(
    Guid Id,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    bool IsActive,
    bool StoreIsActive,
    decimal? Latitude,
    decimal? Longitude,
    string NfcTagUid,
    string QrCode);

internal static class RouteStoreMapper
{
    internal static RouteStoreResponse Map(RouteStore store) =>
        new(
            store.Id,
            store.RouteId,
            store.StoreId,
            store.CustomerId,
            store.Sequence,
            store.IsActive,
            store.StoreIsActive,
            store.Latitude,
            store.Longitude,
            store.NfcTagUid,
            store.QrCode);
}

public sealed record GetRouteStoresQuery(Guid? RouteId) : IQuery<IReadOnlyList<RouteStoreResponse>>;

internal sealed class GetRouteStoresQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetRouteStoresQuery, IReadOnlyList<RouteStoreResponse>>
{
    public async Task<Result<IReadOnlyList<RouteStoreResponse>>> Handle(
        GetRouteStoresQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT s.Id, s.RouteId, s.StoreId, s.CustomerId, s.Sequence, s.IsActive, s.StoreIsActive,
                   s.Latitude, s.Longitude, s.NfcTagUid, s.QrCode
            FROM [fieldsales].RouteStores AS s
            WHERE (@RouteId IS NULL OR s.RouteId = @RouteId)
            ORDER BY s.Sequence, s.Id;
            """;

        List<RouteStoreResponse> rows = (await connection.QueryAsync<RouteStoreResponse>(
            sql,
            new { request.RouteId })).AsList();
        return rows;
    }
}

public sealed record CreateRouteStoreCommand(
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    string? QrCode,
    bool IsActive,
    bool StoreIsActive) : ICommand<RouteStoreResponse>;

internal sealed class CreateRouteStoreCommandValidator : AbstractValidator<CreateRouteStoreCommand>
{
    public CreateRouteStoreCommandValidator()
    {
        RuleFor(x => x.RouteId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}

internal sealed class CreateRouteStoreCommandHandler(
    ISalesRouteRepository routes,
    IRouteStoreRepository stores,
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
        stores.Insert(store);
        Result save = await unitOfWork.SaveAsync(
            FieldSalesErrors.ConcurrencyConflict,
            FieldSalesErrors.ConcurrencyConflict,
            cancellationToken);

        return save.IsFailure ? Result.Failure<RouteStoreResponse>(save.Error) : RouteStoreMapper.Map(store);
    }
}

public sealed record UpdateRouteStoreCommand(
    Guid RouteStoreId,
    Guid RouteId,
    Guid StoreId,
    Guid CustomerId,
    int Sequence,
    decimal? Latitude,
    decimal? Longitude,
    string? NfcTagUid,
    string? QrCode,
    bool IsActive,
    bool StoreIsActive) : ICommand<RouteStoreResponse>;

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

internal sealed class UpdateRouteStoreCommandHandler(
    ISalesRouteRepository routes,
    IRouteStoreRepository stores,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateRouteStoreCommand, RouteStoreResponse>
{
    public async Task<Result<RouteStoreResponse>> Handle(
        UpdateRouteStoreCommand request,
        CancellationToken cancellationToken)
    {
        RouteStore? store = await stores.GetAsync(request.RouteStoreId, cancellationToken);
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
