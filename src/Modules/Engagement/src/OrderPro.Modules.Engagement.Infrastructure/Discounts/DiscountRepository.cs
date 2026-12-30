using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;
using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

internal sealed class DiscountRepository(EngagementDbContext context) : IDiscountRepository, IDiscountAdminPersistence
{
    public async Task<Discount?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        await context.Discounts.FindAsync([id], cancellationToken);

    public async Task<Discount?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default) =>
        await WithTargets(context.Discounts)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Discount>> GetManyForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await WithTargets(context.Discounts)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Discount>> GetManyForReservationAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.Discounts
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Discount>> GetRunningForUpdateAsync(
        DateTime now,
        CancellationToken cancellationToken = default) =>
        await WithTargets(context.Discounts)
            .Where(DiscountWindowPolicy.RunningAt(now))
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public void Insert(Discount discount) => context.Discounts.Add(discount);

    public void Delete(Discount discount) => context.Discounts.Remove(discount);

    public async Task<bool> IsCodeTakenAsync(
        string code,
        Guid? excludeId,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Discount> query = context.Discounts.AsNoTracking().Where(x => x.Code == code);
        if (excludeId is Guid id)
        {
            query = query.Where(x => x.Id != id);
        }

        return await query.AnyAsync(cancellationToken);
    }

    public void SetOriginalRowVersion(Discount discount, byte[] rowVersion) =>
        context.Entry(discount).Property(x => x.RowVersion).OriginalValue = rowVersion;

    public async Task<Result> ApplyAdminUpdateAsync(Discount discount, CancellationToken cancellationToken = default)
    {
        CampaignMutationReceipt[] receipts =
        [
            .. context.ChangeTracker.Entries<CampaignMutationReceipt>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Entity)
        ];

        DiscountProduct[] products = [.. discount.Products];
        Guid[] categoryIds = [.. discount.CatalogCategories.Select(x => x.CategoryId)];
        Guid[] customerIds = [.. discount.Customers.Select(x => x.CustomerId)];
        Guid[] customerCategoryIds = [.. discount.CustomerCategories.Select(x => x.CustomerCategoryId)];
        Guid[] storeCategoryIds = [.. discount.StoreCategories.Select(x => x.StoreCategoryId)];
        Guid[] vendorIds = [.. discount.Vendors.Select(x => x.VendorId)];
        DiscountTier[] tiers = [.. discount.Tiers];

        context.ChangeTracker.Clear();

        await SyncProductsAsync(discount.Id, products, cancellationToken);
        await SyncCatalogCategoriesAsync(discount.Id, categoryIds, cancellationToken);
        await SyncCustomersAsync(discount.Id, customerIds, cancellationToken);
        await SyncCustomerCategoriesAsync(discount.Id, customerCategoryIds, cancellationToken);
        await SyncStoreCategoriesAsync(discount.Id, storeCategoryIds, cancellationToken);
        await SyncVendorsAsync(discount.Id, vendorIds, cancellationToken);
        await SyncTiersAsync(discount.Id, tiers, cancellationToken);

        int updated = await UpdateEditableFieldsAsync(discount, cancellationToken);
        if (updated == 0)
        {
            return Result.Failure(DiscountErrors.NotFound(discount.Id));
        }

        foreach (CampaignMutationReceipt receipt in receipts)
        {
            context.CampaignMutationReceipts.Add(receipt);
        }

        return Result.Success();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Discounts.AnyAsync(x => x.Id == id, cancellationToken);

    public void TrackCollectionChangesOnly(Discount discount)
    {
        EntityEntry<Discount> entry = context.Entry(discount);
        context.ChangeTracker.DetectChanges();
        foreach (PropertyEntry property in entry.Properties)
        {
            property.IsModified = false;
        }

        if (entry.State == EntityState.Modified)
        {
            entry.State = EntityState.Unchanged;
        }
    }

    public Task<int> UpdateEditableFieldsAsync(Discount discount, CancellationToken cancellationToken = default) =>
        context.Discounts
            .Where(x => x.Id == discount.Id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Name, discount.Name)
                    .SetProperty(x => x.Code, discount.Code)
                    .SetProperty(x => x.RequiresCode, discount.RequiresCode)
                    .SetProperty(x => x.Category, discount.Category)
                    .SetProperty(x => x.ValueKind, discount.ValueKind)
                    .SetProperty(x => x.Value, discount.Value)
                    .SetProperty(x => x.MinimumCartAmount, discount.MinimumCartAmount)
                    .SetProperty(x => x.MaximumDiscountAmount, discount.MaximumDiscountAmount)
                    .SetProperty(x => x.PaymentMethodId, discount.PaymentMethodId)
                    .SetProperty(x => x.MinimumQuantity, discount.MinimumQuantity)
                    .SetProperty(x => x.IsExclusive, discount.IsExclusive)
                    .SetProperty(x => x.IsActive, discount.IsActive)
                    .SetProperty(x => x.StartsAtUtc, discount.StartsAtUtc)
                    .SetProperty(x => x.EndsAtUtc, discount.EndsAtUtc)
                    .SetProperty(x => x.Priority, discount.Priority)
                    .SetProperty(x => x.UsageLimit, discount.UsageLimit)
                    .SetProperty(x => x.MaximumDiscountedQuantity, discount.MaximumDiscountedQuantity)
                    .SetProperty(x => x.ComboRules, discount.ComboRules)
                    .SetProperty(x => x.OutsourceId, discount.OutsourceId)
                    .SetProperty(x => x.OutsourceProductDiscountGroupId, discount.OutsourceProductDiscountGroupId)
                    .SetProperty(x => x.OutsourceProductId, discount.OutsourceProductId)
                    .SetProperty(x => x.ImagePath, discount.ImagePath),
                cancellationToken);

    private async Task SyncProductsAsync(
        Guid discountId,
        IReadOnlyList<DiscountProduct> products,
        CancellationToken cancellationToken)
    {
        Guid[] keepIds = [.. products.Select(x => x.ProductId)];
        await context.DiscountProducts
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.ProductId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.DiscountProducts.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.ProductId)
            .ToListAsync(cancellationToken)];

        foreach (DiscountProduct product in products)
        {
            if (!existing.Contains(product.ProductId))
            {
                context.DiscountProducts.Add(DiscountProduct.Rehydrate(
                    Guid.NewGuid(),
                    discountId,
                    product.ProductId,
                    product.Quantity));
                continue;
            }

            await context.DiscountProducts
                .Where(x => x.DiscountId == discountId && x.ProductId == product.ProductId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Quantity, product.Quantity),
                    cancellationToken);
        }
    }

    private async Task SyncCatalogCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.DiscountCatalogCategories
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.DiscountCatalogCategories.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid categoryId in keepIds)
        {
            if (!existing.Contains(categoryId))
            {
                context.DiscountCatalogCategories.Add(
                    DiscountCatalogCategory.Rehydrate(Guid.NewGuid(), discountId, categoryId));
            }
        }
    }

    private async Task SyncCustomersAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        HashSet<Guid> existing = [.. await context.DiscountCustomers.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CustomerId)
            .ToListAsync(cancellationToken)];

        foreach (Guid customerId in keepIds)
        {
            if (!existing.Contains(customerId))
            {
                context.DiscountCustomers.Add(DiscountCustomer.Rehydrate(Guid.NewGuid(), discountId, customerId));
            }
        }

        // Persist inserts before deleting extras so a restricted scheme never
        // becomes temporarily public while audience rows are being replaced.
        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        if (keepIds.Length == 0)
        {
            await context.DiscountCustomers
                .Where(x => x.DiscountId == discountId)
                .ExecuteDeleteAsync(cancellationToken);
            return;
        }

        await context.DiscountCustomers
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CustomerId))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task SyncCustomerCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.DiscountCustomerCategories
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CustomerCategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.DiscountCustomerCategories.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CustomerCategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid customerCategoryId in keepIds)
        {
            if (!existing.Contains(customerCategoryId))
            {
                context.DiscountCustomerCategories.Add(
                    DiscountCustomerCategory.Rehydrate(Guid.NewGuid(), discountId, customerCategoryId));
            }
        }
    }

    private async Task SyncStoreCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.DiscountStoreCategories
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.StoreCategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.DiscountStoreCategories.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.StoreCategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid storeCategoryId in keepIds)
        {
            if (!existing.Contains(storeCategoryId))
            {
                context.DiscountStoreCategories.Add(
                    DiscountStoreCategory.Rehydrate(Guid.NewGuid(), discountId, storeCategoryId));
            }
        }
    }

    private async Task SyncVendorsAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.DiscountVendors
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.VendorId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.DiscountVendors.AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.VendorId)
            .ToListAsync(cancellationToken)];

        foreach (Guid vendorId in keepIds)
        {
            if (!existing.Contains(vendorId))
            {
                context.DiscountVendors.Add(DiscountVendor.Rehydrate(Guid.NewGuid(), discountId, vendorId));
            }
        }
    }

    private async Task SyncTiersAsync(Guid discountId, DiscountTier[] tiers, CancellationToken cancellationToken)
    {
        Guid[] tierIds = await context.DiscountTiers
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
        if (tierIds.Length > 0)
        {
            Guid[] optionIds = await context.DiscountTierGiftOptions
                .Where(x => tierIds.Contains(x.TierId))
                .Select(x => x.Id)
                .ToArrayAsync(cancellationToken);
            if (optionIds.Length > 0)
            {
                await context.DiscountTierGiftOptionItems
                    .Where(x => optionIds.Contains(x.OptionId))
                    .ExecuteDeleteAsync(cancellationToken);
                await context.DiscountTierGiftOptions
                    .Where(x => optionIds.Contains(x.Id))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            await context.DiscountTierProducts
                .Where(x => tierIds.Contains(x.DiscountTierId))
                .ExecuteDeleteAsync(cancellationToken);

            await context.DiscountTiers
                .Where(x => tierIds.Contains(x.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        foreach (DiscountTier tier in tiers)
        {
            context.DiscountTiers.Add(DiscountTier.Rehydrate(
                tier.Id,
                discountId,
                tier.TierOrder,
                tier.RewardKind,
                tier.Percent,
                tier.FixedAmount,
                tier.GiftOptions.ToArray(),
                tier.Products.ToArray(),
                tier.MinQuantity,
                tier.MaxQuantity,
                tier.MinCartons,
                tier.MaxCartons,
                tier.MinAmount,
                tier.MaxAmount,
                tier.MinDistinctProducts,
                tier.MaxDistinctProducts,
                tier.RewardScope));
        }
    }

    private static IQueryable<Discount> WithTargets(IQueryable<Discount> query) =>
        query
            .AsSplitQuery()
            .Include(x => x.Tiers)
                .ThenInclude(tier => tier.GiftOptions)
                .ThenInclude(option => option.Items)
            .Include(x => x.Tiers)
                .ThenInclude(tier => tier.Products)
            .Include(x => x.Products)
            .Include(x => x.CatalogCategories)
            .Include(x => x.Customers)
            .Include(x => x.CustomerCategories)
            .Include(x => x.StoreCategories)
            .Include(x => x.Vendors);
}
