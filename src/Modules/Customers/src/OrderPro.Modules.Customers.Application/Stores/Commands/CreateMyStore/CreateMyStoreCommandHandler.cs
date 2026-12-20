using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Commands.Persistence;
using OrderPro.Modules.Customers.Application.Customers.Commands.Idempotency;
using OrderPro.Modules.Customers.Application.Stores.Commands.PostalInquiry;
using OrderPro.Modules.Customers.Application.Stores.Commands.Registration;
using OrderPro.Modules.Customers.Application.Stores.Coverage;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

internal sealed class CreateMyStoreCommandHandler(
    ICustomerCommandRepository customers,
    ICustomerAccessCommandRepository access,
    IStoreCommandRepository stores,
    ICityCommandRepository cities,
    IMyStorePostalInquiryStore inquiryStore,
    IPricingApi pricing,
    ICustomersUnitOfWork unitOfWork,
    ITransactionExecutor<ICustomersUnitOfWork> transactions,
    IDateTimeProvider clock) : ICommandHandler<CreateMyStoreCommand, CreateMyStoreResponse>
{
    public async Task<Result<CreateMyStoreResponse>> Handle(CreateMyStoreCommand request, CancellationToken cancellationToken)
    {
        string postalCode = StoreRegistrationInput.NormalizeDigits(request.PostalCode);
        if (request.OperationId == Guid.Empty || request.VerificationId == Guid.Empty
            || string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200
            || postalCode.Length != 10)
        {
            return Result.Failure<CreateMyStoreResponse>(
                Error.Problem("Stores.InvalidRegistration", "مشخصات و موقعیت فروشگاه را کامل وارد کنید."));
        }

        if (!await CanRegisterAsync(request, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CustomerNotFound);
        }

        string phone = StoreRegistrationInput.NormalizePhone(request.Phone);
        string? fax = StoreRegistrationInput.NormalizeFax(request.Fax);
        string? roleCode = StoreRegistrationInput.NormalizeRoleCode(request.RoleCode);
        string fingerprint = IdempotencyFingerprint.Compute(JsonSerializer.Serialize(request with
        {
            Name = request.Name.Trim(),
            PostalCode = postalCode,
            RoleCode = roleCode,
            Phone = phone,
            Fax = fax
        }));

        Store? previous = await stores.GetByIdAsync(request.OperationId, cancellationToken);
        if (previous is not null)
        {
            return Replay(previous, request.CustomerId, fingerprint);
        }

        async Task<Result<CreateMyStoreResponse>> ReplayAfterFailureAsync(Error error)
        {
            Store? concurrent = await stores.GetByIdAsync(request.OperationId, cancellationToken);
            if (concurrent is null)
            {
                return Result.Failure<CreateMyStoreResponse>(error);
            }

            return await CanRegisterAsync(request, cancellationToken)
                ? Replay(concurrent, request.CustomerId, fingerprint)
                : Result.Failure<CreateMyStoreResponse>(StoreErrors.CustomerNotFound);
        }

        MyStorePostalInquiryRecord? verification =
            await inquiryStore.GetAsync(request.VerificationId, cancellationToken);
        if (verification is null)
        {
            return await ReplayAfterFailureAsync(StoreErrors.InvalidVerificationId);
        }

        if (verification.ExpiresAtUtc <= clock.UtcNow)
        {
            return await ReplayAfterFailureAsync(StoreErrors.VerificationExpired);
        }

        if (verification.CustomerId != request.CustomerId
            || verification.UserId != request.UserId
            || !string.Equals(verification.PostalCode, postalCode, StringComparison.Ordinal))
        {
            return await ReplayAfterFailureAsync(StoreErrors.VerificationMismatch);
        }

        decimal longitude = verification.Longitude;
        decimal latitude = verification.Latitude;
        string address = verification.Address;
        int? cityId = verification.CityId;

        if (cityId is > 0 && !await cities.ExistsAsync(entity => entity.Id == cityId.Value, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CityNotFound);
        }

        Result<IReadOnlyList<PricingCoverageMatch>> covered =
            await pricing.MatchCoverageAsync(longitude, latitude, cancellationToken);
        if (covered.IsFailure)
        {
            return await ReplayAfterFailureAsync(covered.Error);
        }

        async Task<Result> StageStoreAsync(CancellationToken ct)
        {
            Customer? customer = await customers.GetByIdAsync(request.CustomerId, ct);
            if (customer is not { IsActive: true, IsDeleted: false }
                || !await access.IsMemberAsync(request.UserId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.CustomerNotFound);
            }

            Store? concurrent = await stores.GetByIdAsync(request.OperationId, ct);
            if (concurrent is not null)
            {
                return Replay(concurrent, request.CustomerId, fingerprint);
            }

            DateTime now = clock.UtcNow;
            Result<Store> created = Store.Create(
                request.OperationId,
                request.CustomerId,
                request.Name,
                $"SELF-{request.OperationId:N}",
                now,
                phone: phone,
                fax: fax,
                address: address,
                postalCode: postalCode,
                cityId: cityId,
                latitude: latitude,
                longitude: longitude,
                roleCode: roleCode);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            Store store = created.Value;
            store.RecordRegistration(fingerprint, JsonSerializer.Serialize(covered.Value));
            foreach (PricingCoverageMatch vendor in covered.Value)
            {
                if (!StoreCoverage.TrySelectBranch(vendor, out Guid branchId))
                {
                    continue;
                }

                Result<StoreVendorBranch> mapping =
                    StoreVendorBranch.Create(store.Id, vendor.VendorId, branchId, vendor.VendorId);
                if (mapping.IsFailure)
                {
                    return Result.Failure(mapping.Error);
                }

                stores.InsertVendorBranch(mapping.Value);
            }

            customer.ApplyRegisteredStoreLocation(address, postalCode, now);
            stores.Add(store);

            IReadOnlyList<Guid> grants = await access.GetStoreGrantIdsAsync(request.UserId, request.CustomerId, ct);
            if (grants.Count > 0)
            {
                await access.GrantStoreAccessAsync(request.UserId, request.CustomerId, store.Id, ct);
            }

            return Result.Success();
        }

        Result saved = await CustomerWriteErrors.MapAsync(
            ct => transactions.ExecuteAsync(
                unitOfWork, StageStoreAsync, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct),
            StoreErrors.ConcurrencyConflict,
            CustomerWriteErrors.RegistrationStoreId,
            StoreErrors.ConcurrencyConflict,
            cancellationToken);

        if (saved is Result<CreateMyStoreResponse> replay)
        {
            return replay;
        }

        if (saved.Error == StoreErrors.ConcurrencyConflict)
        {
            return await ReplayAfterFailureAsync(saved.Error);
        }

        if (saved.IsFailure)
        {
            return Result.Failure<CreateMyStoreResponse>(saved.Error);
        }

        await inquiryStore.RemoveAsync(request.VerificationId, cancellationToken);
        return Result.Success(new CreateMyStoreResponse(request.OperationId, covered.Value));
    }

    private async Task<bool> CanRegisterAsync(CreateMyStoreCommand request, CancellationToken cancellationToken) =>
        await customers.ExistsAsync(
            customer => customer.Id == request.CustomerId && customer.IsActive && !customer.IsDeleted, cancellationToken)
        && await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken);

    private static Result<CreateMyStoreResponse> Replay(Store store, Guid customerId, string fingerprint) =>
        store.CustomerId == customerId && store.RegistrationFingerprint == fingerprint
        && store.InitialCoverage is { } snapshot
        && JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot) is { } original
            ? Result.Success(new CreateMyStoreResponse(store.Id, original))
            : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
}
