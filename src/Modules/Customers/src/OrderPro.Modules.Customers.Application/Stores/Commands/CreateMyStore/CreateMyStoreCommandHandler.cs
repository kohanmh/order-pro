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
                Error.Problem("Stores.InvalidRegistration", "?????? ? ?????? ??????? ?? ???? ???? ????."));
        }

        if (!await CanRegisterAsync(request, cancellationToken))
        {
            return Result.Failure<CreateMyStoreResponse>(StoreErrors.CustomerNotFound);
        }

        StoreRegistrationDefinition registration = CustomersOperations.PrepareStoreRegistration(request);
        IdempotencyExecution<CustomersWriteModule, Result> verificationUse = CustomersOperations.ConsumeStoreVerification(registration);
        IdempotencyExecution<CustomersWriteModule, Result> operation = CustomersOperations.CreateMyStore(registration,
            async (id, token) =>
            {
                Store? previous = await stores.GetByIdAsync(id, token);
                return previous is not null
                    ? Replay(previous, request.CustomerId, registration)
                    : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
            }, async token =>
            {
                Store? previous = await stores.GetByIdAsync(request.OperationId, token);
                return previous is not null ? Replay(previous, request.CustomerId, registration) : null;
            });

        async Task<IdempotencyPreparation<PreparedRegistration>> PrepareAsync(IdempotencyPreparationContext context, CancellationToken ct)
        {
            MyStorePostalInquiryRecord? verification =
                await inquiryStore.GetAsync(request.VerificationId, ct);
            if (verification is null)
            {
                return CustomersPreflight.RegistrationVerificationFailure<PreparedRegistration>(StoreErrors.InvalidVerificationId);
            }

            if (verification.ExpiresAtUtc <= clock.UtcNow)
            {
                return CustomersPreflight.RegistrationVerificationFailure<PreparedRegistration>(StoreErrors.VerificationExpired);
            }

            if (verification.VerificationId != request.VerificationId
                || verification.CustomerId != request.CustomerId
                || verification.UserId != request.UserId
                || !string.Equals(verification.PostalCode, postalCode, StringComparison.Ordinal))
            {
                return CustomersPreflight.RegistrationVerificationFailure<PreparedRegistration>(StoreErrors.VerificationMismatch);
            }

            Result secondary = await context.CheckSecondaryAsync(ct);
            if (secondary.IsFailure)
            {
                return CustomersPreflight.RegistrationVerificationFailure<PreparedRegistration>(secondary.Error);
            }

            decimal longitude = verification.Longitude;
            decimal latitude = verification.Latitude;
            int? cityId = verification.CityId;

            if (cityId is > 0 && !await cities.ExistsAsync(entity => entity.Id == cityId.Value, ct))
            {
                return CustomersPreflight.RegistrationVerificationFailure<PreparedRegistration>(StoreErrors.CityNotFound);
            }

            Result<IReadOnlyList<PricingCoverageMatch>> covered =
                await pricing.MatchCoverageAsync(longitude, latitude, ct);
            if (covered.IsFailure)
            {
                return CustomersPreflight.RegistrationCoverageFailure<PreparedRegistration>(covered.Error);
            }
            if (!StoreCoverage.IsValidRegistration(covered.Value))
            {
                return CustomersPreflight.RegistrationCoverageFailure<PreparedRegistration>(
                    Error.Problem("Coverage.Unavailable", "پوشش شعب در دسترس نیست."));
            }
            return IdempotencyPreparation<PreparedRegistration>.Ready(new PreparedRegistration(verification, covered.Value));
        }

        async Task<Result> ExecuteTransactionAsync(PreparedRegistration prepared,
            IdempotencyReservedMutation<CustomersWriteModule, Result> reserve, CancellationToken flowToken)
        {
            MyStorePostalInquiryRecord verification = prepared.Verification;
            IReadOnlyList<PricingCoverageMatch> covered = prepared.Coverage;
            decimal longitude = verification.Longitude;
            decimal latitude = verification.Latitude;
            string address = verification.Address;
            int? cityId = verification.CityId;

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

                return await reserve(async (reservations, token) =>
                {
                    Store? concurrent = await stores.GetByIdAsync(request.OperationId, token);
                    if (concurrent is not null)
                    {
                        Result<CreateMyStoreResponse> replay = Replay(concurrent, request.CustomerId, registration);
                        return replay;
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
                        phone: registration.Phone,
                        fax: registration.Fax,
                        address: address,
                        postalCode: postalCode,
                        cityId: cityId,
                        latitude: latitude,
                        longitude: longitude,
                        roleCode: registration.RoleCode);
                    if (created.IsFailure)
                    {
                        return Result.Failure(created.Error);
                    }

                    Store store = created.Value;
                    registration.RecordRegistration(store, JsonSerializer.Serialize(covered));
                    foreach (PricingCoverageMatch vendor in covered)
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

                    reservations.SetCompletionTime(now);
                    return Result.Success();
                }, ct);
            }

            Result saved = await CustomerWriteErrors.MapAsync(
                ct => transactions.ExecuteAsync(
                    unitOfWork, StageStoreAsync, TransactionIsolation.Serializable, retryOnDeadlock: true, cancellationToken: ct),
                StoreErrors.ConcurrencyConflict,
                CustomerWriteErrors.RegistrationStoreId,
                StoreErrors.ConcurrencyConflict,
                flowToken);

            // The existing owner has committed; only a newly created registration consumes the cache.
            if (saved is Result<CreateMyStoreResponse> || saved.IsFailure)
            {
                return saved;
            }

            await inquiryStore.RemoveAsync(request.VerificationId, flowToken);
            return Result.Success(new CreateMyStoreResponse(request.OperationId, covered));
        }

        IdempotencyPreflightPlan<CustomersWriteModule, Result> preflight = CustomersPreflight.Registration(verificationUse, async ct =>
            await CanRegisterAsync(request, ct) ? Result.Success() : Result.Failure(StoreErrors.CustomerNotFound));

        Result outcome = await idempotency.ExecuteAsync(operation, preflight, PrepareAsync, ExecuteTransactionAsync, cancellationToken);
        return outcome is Result<CreateMyStoreResponse> typed ? typed : Result.Failure<CreateMyStoreResponse>(outcome.Error);
    }

    private sealed record PreparedRegistration(MyStorePostalInquiryRecord Verification, IReadOnlyList<PricingCoverageMatch> Coverage);

    private async Task<bool> CanRegisterAsync(CreateMyStoreCommand request, CancellationToken cancellationToken) =>
        await customers.ExistsAsync(
            customer => customer.Id == request.CustomerId && customer.IsActive && !customer.IsDeleted, cancellationToken)
        && await access.IsMemberAsync(request.UserId, request.CustomerId, cancellationToken);

    private static Result<CreateMyStoreResponse> Replay(Store store, Guid customerId, StoreRegistrationDefinition registration) =>
        store.CustomerId == customerId
        && registration.MatchesFingerprint(store.RegistrationFingerprint)
        && StoreCoverage.ReadRegistration(store.InitialCoverage) is { } original
            ? Result.Success(new CreateMyStoreResponse(store.Id, original))
            : Result.Failure<CreateMyStoreResponse>(CustomerErrors.IdempotencyConflict);
}
