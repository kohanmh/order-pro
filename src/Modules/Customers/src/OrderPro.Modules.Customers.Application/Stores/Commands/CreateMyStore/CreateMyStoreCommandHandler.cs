using System.Text.Json;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Application.Abstractions.Stores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreVendorBranches;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

internal sealed class CreateMyStoreCommandHandler(
    ICustomerRepository customers,
    ICustomerAccessRepository access,
    IStoreRepository stores,
    ICityRepository cities,
    IMyStorePostalInquiryStore inquiryStore,
    IPricingApi pricing,
    IUnitOfWork unitOfWork,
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

        Customer? customer = await customers.GetAsync(request.CustomerId, cancellationToken);
        if (customer is not { IsActive: true, IsDeleted: false }
            || !await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken))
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

        Store? previous = await stores.GetAsync(request.OperationId, cancellationToken);
        if (previous is not null)
        {
            return Replay(previous, request.CustomerId, fingerprint);
        }

        MyStorePostalInquiryRecord? verification =
            await inquiryStore.GetAsync(request.VerificationId, cancellationToken);
        if (verification is null)
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.InvalidVerificationId);
        }

        if (verification.ExpiresAtUtc <= clock.UtcNow)
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.VerificationExpired);
        }

        if (verification.CustomerId != request.CustomerId
            || verification.UserId != request.UserId
            || !string.Equals(verification.PostalCode, postalCode, StringComparison.Ordinal))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.VerificationMismatch);
        }

        decimal longitude = verification.Longitude;
        decimal latitude = verification.Latitude;
        int? cityId = verification.CityId;

        if (cityId is > 0 && !await cities.ExistsAsync(cityId.Value, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CityNotFound);
        }

        Result<IReadOnlyList<PricingCoverageMatch>> covered =
            await pricing.MatchCoverageAsync(longitude, latitude, cancellationToken);
        if (covered.IsFailure)
        {
            return Result.Failure<CreateMyStoreResponse>(covered.Error);
        }

        Result saved = await unitOfWork.ExecuteRegistrationAsync(async ct =>
        {
            await customers.LockAsync(request.CustomerId, ct);
            unitOfWork.ClearChanges();
            Customer? lockedCustomer = await customers.GetAsync(request.CustomerId, ct);
            if (lockedCustomer is not { IsActive: true, IsDeleted: false }
                || !await access.IsMemberAsync(request.UserId, request.CustomerId, ct))
            {
                return Result.Failure(StoreErrors.CustomerNotFound);
            }

            Store? concurrent = await stores.GetAsync(request.OperationId, ct);
            if (concurrent is not null)
            {
                return Result.Failure(StoreErrors.ConcurrencyConflict);
            }

            MyStorePostalInquiryRecord? currentVerification =
                await inquiryStore.GetAsync(request.VerificationId, ct);
            if (currentVerification is null)
            {
                return Result.Failure(StoreErrors.InvalidVerificationId);
            }

            if (currentVerification.ExpiresAtUtc <= clock.UtcNow)
            {
                return Result.Failure(StoreErrors.VerificationExpired);
            }

            if (currentVerification.CustomerId != request.CustomerId
                || currentVerification.UserId != request.UserId
                || !string.Equals(currentVerification.PostalCode, postalCode, StringComparison.Ordinal))
            {
                return Result.Failure(StoreErrors.VerificationMismatch);
            }

            Result<Store> created = Store.Create(
                request.OperationId,
                request.CustomerId,
                request.Name,
                $"SELF-{request.OperationId:N}",
                clock.UtcNow,
                phone: phone,
                fax: fax,
                address: currentVerification.Address,
                postalCode: postalCode,
                cityId: currentVerification.CityId,
                latitude: currentVerification.Latitude,
                longitude: currentVerification.Longitude,
                roleCode: roleCode);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            Store store = created.Value;
            store.RecordRegistration(fingerprint, JsonSerializer.Serialize(covered.Value));
            lockedCustomer.ApplyRegisteredStoreLocation(
                currentVerification.Address, postalCode, clock.UtcNow);
            stores.Insert(store);
            foreach (PricingCoverageMatch vendor in covered.Value)
            {
                if (!StoreCoverage.TrySelectBranch(vendor, out Guid branchId))
                {
                    continue;
                }

                Result<StoreVendorBranch> mapping = StoreVendorBranch.Create(
                    store.Id, vendor.VendorId, branchId, vendor.VendorId);
                if (mapping.IsFailure)
                {
                    return Result.Failure(mapping.Error);
                }

                stores.InsertVendorBranch(mapping.Value);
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

        if (saved.IsFailure)
        {
            return Result.Failure<CreateMyStoreResponse>(saved.Error);
        }

        await inquiryStore.RemoveAsync(request.VerificationId, cancellationToken);
        return Result.Success(new CreateMyStoreResponse(request.OperationId, covered.Value));
    }

    private static Result<CreateMyStoreResponse> Replay(Store store, Guid customerId, string fingerprint) =>
        store.CustomerId == customerId && store.RegistrationFingerprint == fingerprint
        && store.InitialCoverage is { } snapshot
        && JsonSerializer.Deserialize<PricingCoverageMatch[]>(snapshot) is { } original
            ? Result.Success(new CreateMyStoreResponse(store.Id, original))
            : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
}
