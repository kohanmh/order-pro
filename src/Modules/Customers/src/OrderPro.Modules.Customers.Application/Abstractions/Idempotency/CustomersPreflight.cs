using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

// Preserve the existing operation-specific eligibility. Never infer eligibility from exception text.
internal static class CustomersPreflight
{
    internal static IdempotencyPreparation<T> OrderingFailure<T>(Error error) =>
        error == CustomerErrors.OrderingMethodsUnavailable || error == CustomerErrors.InvalidPaymentMethods || error == CustomerErrors.InvalidDeliveryMethods
            ? IdempotencyPreparation<T>.RejectAndRecheck(error, IdempotencyRecheckMode.CommittedPrimary)
            : IdempotencyPreparation<T>.Reject(error);

    internal static IdempotencyPreparation<T> VendorBranchFailure<T>(Error error) =>
        error == StoreErrors.VendorBranchMismatch
            ? IdempotencyPreparation<T>.RejectAndRecheck(error, IdempotencyRecheckMode.CommittedPrimary)
            : IdempotencyPreparation<T>.Reject(error);

    internal static IdempotencyPreparation<T> RegistrationVerificationFailure<T>(Error error)
    {
        if (error == StoreErrors.InvalidVerificationId || error == StoreErrors.VerificationExpired || error == StoreErrors.CityNotFound)
        {
            return IdempotencyPreparation<T>.RejectAndRecheck(error, IdempotencyRecheckMode.PrimaryAndSecondaryEvidence);
        }
        if (error == StoreErrors.VerificationMismatch || error == CustomerErrors.IdempotencyConflict)
        {
            return IdempotencyPreparation<T>.RejectAndRecheck(error, IdempotencyRecheckMode.PrimaryEvidence);
        }
        return IdempotencyPreparation<T>.Reject(error);
    }

    // Only an explicit failed coverage Result was eligible before the refactor; thrown provider errors are not.
    internal static IdempotencyPreparation<T> RegistrationCoverageFailure<T>(Error error) =>
        IdempotencyPreparation<T>.RejectAndRecheck(error, IdempotencyRecheckMode.PrimaryAndSecondaryEvidence);

    internal static IdempotencyPreflightPlan<CustomersWriteModule, Result> Registration(
        IdempotencyExecution<CustomersWriteModule, Result> verificationUse, Func<CancellationToken, Task<Result>> authorizeRecheck) =>
        new(verificationUse, authorizeRecheck, saved => saved is not Result<CreateMyStoreResponse> && saved.Error == StoreErrors.ConcurrencyConflict
            ? IdempotencyRecheckMode.PrimaryAndSecondaryEvidence : IdempotencyRecheckMode.None);
}
