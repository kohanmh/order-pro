using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Engagement.Application.Abstractions.Data;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Discounts;
using OrderPro.Modules.Engagement.Infrastructure.Database;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts;

// Owns the existing transactional aggregate replacement path.
internal sealed class DiscountAdminPersistence(EngagementDbContext context, IUnitOfWork unitOfWork) : IDiscountAdminPersistence
{
    public async Task<Result> ApplyAdminUpdateAsync(Discount discount, CancellationToken cancellationToken = default)
    {
        DiscountProduct[] products = [.. discount.Products];
        Guid[] categoryIds = [.. discount.CatalogCategories.Select(x => x.CategoryId)];
        Guid[] customerIds = [.. discount.Customers.Select(x => x.CustomerId)];
        Guid[] customerCategoryIds = [.. discount.CustomerCategories.Select(x => x.CustomerCategoryId)];
        Guid[] storeCategoryIds = [.. discount.StoreCategories.Select(x => x.StoreCategoryId)];
        Guid[] vendorIds = [.. discount.Vendors.Select(x => x.VendorId)];
        DiscountTier[] tiers = [.. discount.Tiers];

        // The shared reservation is attached to EF and must stay tracked until the
        // owning transaction stages and saves completion. Detach only the old
        // aggregate graph before the existing set-based replacement.
        if (unitOfWork is not EfUnitOfWork<EngagementDbContext> owner)
        {
            throw new InvalidOperationException("Discount replacement requires its scoped unit of work.");
        }

        LegacyResourceReceiptLifecycle.DetachBusinessGraphPreservingReceipts(context, owner);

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

        return Result.Success();
    }

    private Task<int> UpdateEditableFieldsAsync(Discount discount, CancellationToken cancellationToken = default) =>
        context.Set<Discount>()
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
        await context.Set<DiscountProduct>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.ProductId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.Set<DiscountProduct>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.ProductId)
            .ToListAsync(cancellationToken)];

        foreach (DiscountProduct product in products)
        {
            if (!existing.Contains(product.ProductId))
            {
                context.Set<DiscountProduct>().Add(DiscountProduct.Rehydrate(
                    Guid.NewGuid(),
                    discountId,
                    product.ProductId,
                    product.Quantity));
                continue;
            }

            await context.Set<DiscountProduct>()
                .Where(x => x.DiscountId == discountId && x.ProductId == product.ProductId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(x => x.Quantity, product.Quantity),
                    cancellationToken);
        }
    }

    private async Task SyncCatalogCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.Set<DiscountCatalogCategory>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.Set<DiscountCatalogCategory>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid categoryId in keepIds)
        {
            if (!existing.Contains(categoryId))
            {
                context.Set<DiscountCatalogCategory>().Add(
                    DiscountCatalogCategory.Rehydrate(Guid.NewGuid(), discountId, categoryId));
            }
        }
    }

    private async Task SyncCustomersAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        HashSet<Guid> existing = [.. await context.Set<DiscountCustomer>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CustomerId)
            .ToListAsync(cancellationToken)];

        foreach (Guid customerId in keepIds)
        {
            if (!existing.Contains(customerId))
            {
                context.Set<DiscountCustomer>().Add(DiscountCustomer.Rehydrate(Guid.NewGuid(), discountId, customerId));
            }
        }

        // Persist inserts before deleting extras so a restricted scheme never
        // becomes temporarily public while audience rows are being replaced.
        if (context.ChangeTracker.HasChanges())
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        if (keepIds.Length == 0)
        {
            await context.Set<DiscountCustomer>()
                .Where(x => x.DiscountId == discountId)
                .ExecuteDeleteAsync(cancellationToken);
            return;
        }

        await context.Set<DiscountCustomer>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CustomerId))
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task SyncCustomerCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.Set<DiscountCustomerCategory>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.CustomerCategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.Set<DiscountCustomerCategory>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.CustomerCategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid customerCategoryId in keepIds)
        {
            if (!existing.Contains(customerCategoryId))
            {
                context.Set<DiscountCustomerCategory>().Add(
                    DiscountCustomerCategory.Rehydrate(Guid.NewGuid(), discountId, customerCategoryId));
            }
        }
    }

    private async Task SyncStoreCategoriesAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.Set<DiscountStoreCategory>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.StoreCategoryId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.Set<DiscountStoreCategory>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.StoreCategoryId)
            .ToListAsync(cancellationToken)];

        foreach (Guid storeCategoryId in keepIds)
        {
            if (!existing.Contains(storeCategoryId))
            {
                context.Set<DiscountStoreCategory>().Add(
                    DiscountStoreCategory.Rehydrate(Guid.NewGuid(), discountId, storeCategoryId));
            }
        }
    }

    private async Task SyncVendorsAsync(Guid discountId, Guid[] keepIds, CancellationToken cancellationToken)
    {
        await context.Set<DiscountVendor>()
            .Where(x => x.DiscountId == discountId && !keepIds.Contains(x.VendorId))
            .ExecuteDeleteAsync(cancellationToken);

        HashSet<Guid> existing = [.. await context.Set<DiscountVendor>().AsNoTracking()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.VendorId)
            .ToListAsync(cancellationToken)];

        foreach (Guid vendorId in keepIds)
        {
            if (!existing.Contains(vendorId))
            {
                context.Set<DiscountVendor>().Add(DiscountVendor.Rehydrate(Guid.NewGuid(), discountId, vendorId));
            }
        }
    }

    private async Task SyncTiersAsync(Guid discountId, DiscountTier[] tiers, CancellationToken cancellationToken)
    {
        Guid[] tierIds = await context.Set<DiscountTier>()
            .Where(x => x.DiscountId == discountId)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
        if (tierIds.Length > 0)
        {
            Guid[] optionIds = await context.Set<DiscountTierGiftOption>()
                .Where(x => tierIds.Contains(x.TierId))
                .Select(x => x.Id)
                .ToArrayAsync(cancellationToken);
            if (optionIds.Length > 0)
            {
                await context.Set<DiscountTierGiftOptionItem>()
                    .Where(x => optionIds.Contains(x.OptionId))
                    .ExecuteDeleteAsync(cancellationToken);
                await context.Set<DiscountTierGiftOption>()
                    .Where(x => optionIds.Contains(x.Id))
                    .ExecuteDeleteAsync(cancellationToken);
            }

            await context.Set<DiscountTierProduct>()
                .Where(x => tierIds.Contains(x.DiscountTierId))
                .ExecuteDeleteAsync(cancellationToken);

            await context.Set<DiscountTier>()
                .Where(x => tierIds.Contains(x.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        foreach (DiscountTier tier in tiers)
        {
            context.Set<DiscountTier>().Add(DiscountTier.Rehydrate(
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

}
