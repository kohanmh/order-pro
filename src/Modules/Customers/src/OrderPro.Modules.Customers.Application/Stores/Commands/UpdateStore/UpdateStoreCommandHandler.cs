using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Data;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;
using OrderPro.Modules.Customers.Domain.Cities;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.StoreCategories;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.UpdateStore;

internal sealed class UpdateStoreCommandHandler(
    IStoreRepository storeRepository,
    ICityRepository cityRepository,
    IStoreCategoryRepository storeCategoryRepository,
    ICustomerMutationReceiptRepository receiptRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateStoreCommand>
{
    public async Task<Result> Handle(UpdateStoreCommand request, CancellationToken cancellationToken)
    {
        Guid[] categories = IdentifierNormalizer.Normalize(request.CategoryIds);
        Guid[] payments = IdentifierNormalizer.Normalize(request.AllowedPaymentMethodIds);
        Guid[] deliveries = IdentifierNormalizer.Normalize(request.AllowedDeliveryMethodIds);

        string fingerprint = IdempotencyFingerprint.Compute(
            request.Id,
            request.Name,
            request.Code,
            request.Phone,
            request.Fax,
            request.Address,
            request.PostalCode,
            request.Latitude,
            request.Longitude,
            request.CityId,
            request.TagCode,
            request.NfcTagUid,
            request.VisitQrCode,
            request.Description,
            request.DiscountPercent,
            string.Join(',', categories),
            string.Join(',', payments),
            string.Join(',', deliveries),
            request.IsActive,
            request.RowVersion);

        IdempotencyDecision replay = await IdempotencyGuard.EvaluateAsync(
            receiptRepository,
            request.IdempotencyKey,
            fingerprint,
            cancellationToken);

        if (replay.Error is not null)
        {
            return Result.Failure(replay.Error);
        }

        if (replay.ShouldReplay)
        {
            return Result.Success();
        }

        if (request.CityId is not null && !await cityRepository.ExistsAsync(request.CityId.Value, cancellationToken))
        {
            return Result.Failure(StoreErrors.CityNotFound);
        }

        if (!await storeCategoryRepository.ExistAllAsync(categories, cancellationToken))
        {
            return Result.Failure(StoreErrors.InvalidCategories);
        }

        byte[] rowVersion;
        try
        {
            rowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            return Result.Failure(StoreErrors.InvalidRowVersion);
        }

        Store? store = await storeRepository.GetForUpdateAsync(request.Id, cancellationToken);
        if (store is null)
        {
            return Result.Failure(StoreErrors.NotFound(request.Id));
        }

        storeRepository.SetOriginalRowVersion(store, rowVersion);

        if (!string.IsNullOrWhiteSpace(request.Name) && !string.IsNullOrWhiteSpace(request.Code))
        {
            store.UpdateIdentity(request.Name, request.Code);
        }
        else if (!string.IsNullOrWhiteSpace(request.Name))
        {
            store.UpdateIdentity(request.Name, store.Code);
        }
        else if (!string.IsNullOrWhiteSpace(request.Code))
        {
            store.UpdateIdentity(store.Name, request.Code);
        }

        Result configureResult = store.Configure(
            request.Phone ?? store.Phone,
            request.Fax ?? store.Fax,
            request.Address ?? store.Address,
            request.PostalCode ?? store.PostalCode,
            request.Latitude ?? store.Latitude,
            request.Longitude ?? store.Longitude,
            request.CityId ?? store.CityId,
            request.TagCode ?? store.TagCode,
            request.NfcTagUid ?? store.NfcTagGuid,
            request.VisitQrCode ?? store.VisitQrCode,
            request.Description ?? store.Description,
            request.DiscountPercent,
            request.IsActive,
            dateTimeProvider.UtcNow);

        if (configureResult.IsFailure)
        {
            return configureResult;
        }

        store.ReplaceCategories(categories);
        await storeRepository.ReplaceMethodRestrictionsAsync(store.Id, payments, deliveries, cancellationToken);

        receiptRepository.Insert(CustomerMutationReceipt.Create(
            request.IdempotencyKey.Trim(),
            fingerprint,
            store.Id,
            dateTimeProvider.UtcNow));

        return await unitOfWork.SaveAsync(
            StoreErrors.ConcurrencyConflict,
            StoreErrors.CodeAlreadyExists,
            cancellationToken);
    }
}
