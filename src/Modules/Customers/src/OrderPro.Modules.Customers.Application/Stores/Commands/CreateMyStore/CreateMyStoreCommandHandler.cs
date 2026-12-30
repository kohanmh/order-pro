using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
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
    IPricingCoverageApi pricing,
    IBusinessIdempotency<CustomersWriteModule> idempotency,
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
        string normalizedPayload = JsonSerializer.Serialize(request with
        {
            Name = request.Name.Trim(),
            PostalCode = postalCode,
            RoleCode = roleCode,
            Phone = phone,
            Fax = fax
        });
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeUntaggedJson(normalizedPayload);
        string historicalFingerprint = CustomersIdempotencyPolicy.HistoricalStoreFingerprint(normalizedPayload);
        BusinessIdempotencyRequest operation = idempotency.Prepare(new IdempotencyOperation("customers.create-my-store", request.OperationId.ToString("D"), fingerprint));
        BusinessIdempotencyRequest verificationUse = idempotency.Prepare(new IdempotencyOperation("customers.consume-store-verification", request.VerificationId.ToString("D"), fingerprint));

        async Task<Result<CreateMyStoreResponse>?> ReadReplayAsync()
        {
            BusinessIdempotencyResult receipt = await idempotency.InspectAsync(operation, cancellationToken);
            if (receipt.Status != BusinessIdempotencyStatus.Available
                && (receipt.Status != BusinessIdempotencyStatus.Replay || receipt.ResourceId != request.OperationId))
            {
                return Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
            }

            Store? previous = await stores.GetByIdAsync(request.OperationId, cancellationToken);
            if (previous is not null)
            {
                return Replay(previous, request.CustomerId, fingerprint, historicalFingerprint);
            }

            return receipt.Status == BusinessIdempotencyStatus.Replay
                ? Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict)
                : null;
        }

        if (await ReadReplayAsync() is { } recorded)
        {
            return recorded;
        }

        async Task<bool> IsVerificationClaimedAsync() =>
            (await idempotency.InspectAsync(verificationUse, cancellationToken)).Status != BusinessIdempotencyStatus.Available;

        async Task<Result<CreateMyStoreResponse>> ReplayAfterFailureAsync(Error error, bool checkVerificationUse = false)
        {
            bool verificationClaimed = checkVerificationUse && await IsVerificationClaimedAsync();
            Result<CreateMyStoreResponse>? concurrent = await ReadReplayAsync();
            if (concurrent is null && !verificationClaimed)
            {
                return Result.Failure<CreateMyStoreResponse>(error);
            }

            return await CanRegisterAsync(request, cancellationToken)
                ? concurrent ?? Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict)
                : Result.Failure<CreateMyStoreResponse>(StoreErrors.CustomerNotFound);
        }

        MyStorePostalInquiryRecord? verification =
            await inquiryStore.GetAsync(request.VerificationId, cancellationToken);
        if (verification is null)
        {
            return await ReplayAfterFailureAsync(StoreErrors.InvalidVerificationId, checkVerificationUse: true);
        }

        if (verification.ExpiresAtUtc <= clock.UtcNow)
        {
            return await ReplayAfterFailureAsync(StoreErrors.VerificationExpired, checkVerificationUse: true);
        }

        if (verification.VerificationId != request.VerificationId
            || verification.CustomerId != request.CustomerId
            || verification.UserId != request.UserId
            || !string.Equals(verification.PostalCode, postalCode, StringComparison.Ordinal))
        {
            return await ReplayAfterFailureAsync(StoreErrors.VerificationMismatch);
        }

        if (await IsVerificationClaimedAsync())
        {
            return await ReplayAfterFailureAsync(CustomerErrors.IdempotencyConflict);
        }

        decimal longitude = verification.Longitude;
        decimal latitude = verification.Latitude;
        string address = verification.Address;
        int? cityId = verification.CityId;

        if (cityId is > 0 && !await cities.ExistsAsync(entity => entity.Id == cityId.Value, cancellationToken))
        {
            return await ReplayAfterFailureAsync(StoreErrors.CityNotFound, checkVerificationUse: true);
        }

        Result<IReadOnlyList<PricingCoverageMatch>> covered =
            await pricing.MatchCoverageAsync(longitude, latitude, cancellationToken);
        if (covered.IsFailure)
        {
            return await ReplayAfterFailureAsync(covered.Error, checkVerificationUse: true);
        }

        async Task<Result> StageStoreAsync(CancellationToken ct)
        {
            if (!await customers.TryLockRegistrationAsync(ct))
            {
                return Result.Failure(StoreErrors.ConcurrencyConflict);
            }

            Customer? customer = await customers.GetByIdAsync(request.CustomerId, ct);
            if (customer is not { IsActive: true, IsDeleted: false }
                || !await access.IsMemberAsync(request.UserId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.CustomerNotFound);
            }

            return await idempotency.ExecuteWithReplayAsync(operation, async (reservations, token) =>
            {
                Store? concurrent = await stores.GetByIdAsync(request.OperationId, token);
                if (concurrent is not null)
                {
                    Result<CreateMyStoreResponse> replay = Replay(concurrent, request.CustomerId, fingerprint, historicalFingerprint);
                    return replay.IsSuccess ? IdempotencyMutation.Completed(replay, concurrent.Id, clock.UtcNow) : (IdempotencyMutation)replay;
                }

                Result verificationReservation = await reservations.ReserveAdditionalAsync(verificationUse, token);
                if (verificationReservation.IsFailure)
                {
                    return Result.Failure<CreateMyStoreResponse>(verificationReservation.Error);
                }

                DateTime now = clock.UtcNow;
                if (verification.ExpiresAtUtc <= now)
                {
                    return Result.Failure<CreateMyStoreResponse>(StoreErrors.VerificationExpired);
                }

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
                store.RecordRegistration(fingerprint.Current, JsonSerializer.Serialize(covered.Value));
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

                IReadOnlyList<Guid> grants = await access.GetStoreGrantIdsAsync(request.UserId, request.CustomerId, token);
                if (grants.Count > 0)
                {
                    await access.GrantStoreAccessAsync(request.UserId, request.CustomerId, store.Id, token);
                }

                return IdempotencyMutation.Completed(Result.Success(), store.Id, now);
            }, async (receipt, token) =>
            {
                if (receipt.ResourceId != request.OperationId)
                {
                    return Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
                }
                Store? concurrent = await stores.GetByIdAsync(request.OperationId, token);
                return concurrent is not null
                    ? Replay(concurrent, request.CustomerId, fingerprint, historicalFingerprint)
                    : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
            }, error => Result.Failure<CreateMyStoreResponse>(error), ct);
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
            return await ReplayAfterFailureAsync(saved.Error, checkVerificationUse: true);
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

    private static Result<CreateMyStoreResponse> Replay(Store store, Guid customerId, VersionedBusinessFingerprint fingerprint, string historicalFingerprint) =>
        store.CustomerId == customerId
        && (fingerprint.Matches(store.RegistrationFingerprint ?? string.Empty) || store.RegistrationFingerprint == historicalFingerprint)
        && store.InitialCoverage is { } snapshot
        && JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot) is { } original
            ? Result.Success(new CreateMyStoreResponse(store.Id, original))
            : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
}
