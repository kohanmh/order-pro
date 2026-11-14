using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Domain.VendorPrices;
using OrderPro.Modules.Pricing.Domain.VendorProducts;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;

internal sealed class ImportVendorPricesCommandHandler(
    IVendorPriceRepository vendorPriceRepository,
    IVendorProductRepository vendorProductRepository,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportVendorPricesCommand, ImportVendorPricesResult>
{
    public async Task<Result<ImportVendorPricesResult>> Handle(
        ImportVendorPricesCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportVendorPriceItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportVendorPricesResult>(VendorPriceErrors.EmptySelection);
        }

        DateTime now = dateTimeProvider.UtcNow;
        var results = new ImportVendorPriceItemResult[items.Count];

        Guid[] ids = [.. items.Select(item => item.Id).Distinct()];
        Guid[] vendorProductIds = [.. items.Select(item => item.VendorProductId).Distinct()];

        var byId = (await vendorPriceRepository.GetByIdsForUpdateAsync(ids, cancellationToken))
            .ToDictionary(x => x.Id);

        IReadOnlySet<Guid> existingVendorProductIds =
            await vendorProductRepository.GetExistingIdsAsync(vendorProductIds, cancellationToken);

        var claimedIds = new HashSet<Guid>();
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportVendorPriceItem item = items[i];
            Result<bool> apply = item.Action == ImportVendorPriceActions.Archive
                ? ApplyArchive(item, byId)
                : ApplyUpsert(item, byId, existingVendorProductIds, claimedIds, now);

            if (apply.IsFailure)
            {
                results[i] = new ImportVendorPriceItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportVendorPriceItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportVendorPricesResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            VendorPriceErrors.ConcurrencyConflict,
            VendorPriceErrors.AlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportVendorPriceItemResult(
                    items[index].Id,
                    false,
                    saveResult.Error.Code);
            }
        }

        return new ImportVendorPricesResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportVendorPriceItem item,
        Dictionary<Guid, VendorPrice> byId)
    {
        if (!byId.TryGetValue(item.Id, out VendorPrice? price))
        {
            return false;
        }

        vendorPriceRepository.SetOriginalRowVersion(price, price.RowVersion);
        price.Deactivate();
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportVendorPriceItem item,
        Dictionary<Guid, VendorPrice> byId,
        IReadOnlySet<Guid> existingVendorProductIds,
        HashSet<Guid> claimedIds,
        DateTime now)
    {
        Guid? customerId = item.CustomerId is Guid customer && customer != Guid.Empty ? customer : null;
        Guid? storeId = item.StoreId is Guid store && store != Guid.Empty ? store : null;
        Guid? createdByUserId = item.CreatedByUserId is Guid user && user != Guid.Empty ? user : null;
        DateTime validFromUtc = item.ValidFromUtc == default ? now : item.ValidFromUtc;

        if (!existingVendorProductIds.Contains(item.VendorProductId))
        {
            return Result.Failure<bool>(VendorProductErrors.NotFound(item.VendorProductId));
        }

        if (!claimedIds.Add(item.Id))
        {
            return Result.Failure<bool>(VendorPriceErrors.AlreadyExists);
        }

        if (byId.TryGetValue(item.Id, out VendorPrice? existing))
        {
            Result configure = existing.Configure(
                item.VendorProductId,
                customerId,
                storeId,
                item.MinimumQuantity,
                item.Price,
                item.UnitCost,
                validFromUtc,
                item.ValidUntilUtc,
                item.IsActive);

            if (configure.IsFailure)
            {
                return Result.Failure<bool>(configure.Error);
            }

            vendorPriceRepository.SetOriginalRowVersion(existing, existing.RowVersion);
            return true;
        }

        Result<VendorPrice> createResult = VendorPrice.Create(
            item.Id,
            item.VendorProductId,
            customerId,
            storeId,
            item.MinimumQuantity,
            item.Price,
            item.UnitCost,
            validFromUtc,
            item.ValidUntilUtc,
            now,
            createdByUserId);

        if (createResult.IsFailure)
        {
            return Result.Failure<bool>(createResult.Error);
        }

        VendorPrice price = createResult.Value;
        Result configured = price.Configure(
            item.VendorProductId,
            customerId,
            storeId,
            item.MinimumQuantity,
            item.Price,
            item.UnitCost,
            validFromUtc,
            item.ValidUntilUtc,
            item.IsActive);

        if (configured.IsFailure)
        {
            return Result.Failure<bool>(configured.Error);
        }

        vendorPriceRepository.Insert(price);
        byId[price.Id] = price;
        return true;
    }
}
