using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Stores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

internal sealed class CreateMyStoreCommandHandler(
    ICustomerRepository customers, ICustomerAccessRepository access, IStoreRepository stores,
    ICityRepository cities, IPricingApi pricing, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateMyStoreCommand, CreateMyStoreResponse>
{
    public async Task<Result<CreateMyStoreResponse>> Handle(CreateMyStoreCommand request, CancellationToken cancellationToken)
    {
        if (request.OperationId == Guid.Empty || request.CityId <= 0 ||
            string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(request.Address) || request.Address.Trim().Length > 1000)
        {
            return Result.Failure<CreateMyStoreResponse>(
                Error.Problem("Stores.InvalidRegistration", "مشخصات و موقعیت فروشگاه را کامل وارد کنید."));
        }

        if (request.PostalCode is not { Length: 10 } || request.PostalCode.Any(value => !char.IsAsciiDigit(value)))
        {
            return Result.Failure<CreateMyStoreResponse>(Error.Problem("Stores.InvalidPostalCode", "کد پستی باید ۱۰ رقم باشد."));
        }

        if (request.Longitude is not (>= -180 and <= 180) || request.Latitude is not (>= -90 and <= 90))
        {
            return Result.Failure<CreateMyStoreResponse>(Error.Problem("Stores.InvalidCoordinates", "موقعیت فروشگاه روی نقشه معتبر نیست."));
        }

        Customer? customer = await customers.GetAsync(request.CustomerId, cancellationToken);
        if (customer is not { IsActive: true, IsDeleted: false }
            || !await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CustomerNotFound);
        }

        decimal longitude = decimal.Round(request.Longitude.Value, 10, MidpointRounding.AwayFromZero);
        decimal latitude = decimal.Round(request.Latitude.Value, 10, MidpointRounding.AwayFromZero);
        string fingerprint = IdempotencyFingerprint.Compute(JsonSerializer.Serialize(request with
        {
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            Longitude = longitude,
            Latitude = latitude
        }));
        Store? previous = await stores.GetAsync(request.OperationId, cancellationToken);
        if (previous is not null)
        {
            return Replay(previous, request.CustomerId, fingerprint);
        }

        if (!await cities.ExistsAsync(request.CityId, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CityNotFound);
        }

        Result<IReadOnlyList<PricingCoverageMatch>> covered =
            await pricing.MatchCoverageAsync(longitude, latitude, cancellationToken);
        if (covered.IsFailure)
        {
            return Result.Failure<CreateMyStoreResponse>(covered.Error);
        }

        Result<Store> created = Store.Create(
            request.OperationId, request.CustomerId, request.Name, $"SELF-{request.OperationId:N}", clock.UtcNow,
            address: request.Address, postalCode: request.PostalCode, cityId: request.CityId,
            latitude: latitude, longitude: longitude);
        if (created.IsFailure)
        {
            return Result.Failure<CreateMyStoreResponse>(created.Error);
        }

        Store store = created.Value;
        store.RecordRegistration(fingerprint, JsonSerializer.Serialize(covered.Value));
        List<StoreVendorBranch> mappings = [];
        foreach (PricingCoverageMatch vendor in covered.Value)
        {
            if (!StoreCoverage.TrySelectBranch(vendor, out Guid branchId))
            {
                continue;
            }

            Result<StoreVendorBranch> mapping = StoreVendorBranch.Create(store.Id, vendor.VendorId, branchId, vendor.VendorId);
            if (mapping.IsFailure)
            {
                return Result.Failure<CreateMyStoreResponse>(mapping.Error);
            }
            mappings.Add(mapping.Value);
        }

        Result saved = await unitOfWork.ExecuteRegistrationAsync(async ct =>
        {
            if (!await access.IsMemberAsync(request.UserId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.CustomerNotFound);
            }

            stores.Insert(store);
            foreach (StoreVendorBranch mapping in mappings)
            {
                stores.InsertVendorBranch(mapping);
            }

            IReadOnlyList<Guid> grants = await access.GetStoreGrantIdsAsync(request.UserId, request.CustomerId, ct);
            if (grants.Count > 0)
            {
                await access.GrantStoreAccessAsync(request.UserId, request.CustomerId, store.Id, ct);
            }

            return Result.Success();
        }, StoreErrors.ConcurrencyConflict, cancellationToken);

        if (saved.Error == StoreErrors.ConcurrencyConflict)
        {
            unitOfWork.ClearChanges();
            Store? concurrent = await stores.GetAsync(request.OperationId, cancellationToken);
            if (concurrent is not null)
            {
                return Replay(concurrent, request.CustomerId, fingerprint);
            }
        }

        return saved.IsSuccess
            ? Result.Success(new CreateMyStoreResponse(store.Id, covered.Value))
            : Result.Failure<CreateMyStoreResponse>(saved.Error);
    }

    private static Result<CreateMyStoreResponse> Replay(Store store, Guid customerId, string fingerprint) =>
        store.CustomerId == customerId && store.RegistrationFingerprint == fingerprint
            && store.InitialCoverage is { } snapshot
            && JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot) is { } original
            ? Result.Success(new CreateMyStoreResponse(store.Id, original))
            : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
}
