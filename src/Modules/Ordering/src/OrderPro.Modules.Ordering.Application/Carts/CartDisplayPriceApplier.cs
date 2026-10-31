using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Domain.Carts;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartDisplayPriceApplier
{
    public static async Task<IReadOnlyList<CartResponse>> ApplyAsync(
        IReadOnlyList<CartResponse> carts,
        ICatalogRuleClient catalogRules,
        ICustomerRuleClient customerRules,
        IEngagementDiscountClient discounts,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (carts.Count == 0 || string.IsNullOrWhiteSpace(bearer))
        {
            return carts;
        }

        var priced = new List<CartResponse>(carts.Count);
        foreach (CartResponse cart in carts)
        {
            priced.Add(await ApplyCartAsync(
                cart,
                catalogRules,
                customerRules,
                discounts,
                bearer,
                cancellationToken));
        }

        return priced;
    }

    public static async Task<CartResponse> ApplyCartAsync(
        CartResponse cart,
        ICatalogRuleClient catalogRules,
        ICustomerRuleClient customerRules,
        IEngagementDiscountClient discounts,
        string bearer,
        CancellationToken cancellationToken)
    {
        if (cart.VendorBranches.Count == 0)
        {
            return WithTotals(cart, []);
        }

        if (string.IsNullOrWhiteSpace(bearer))
        {
            return WithTotals(cart, cart.VendorBranches);
        }

        Guid[] productIds = [.. cart.VendorBranches
            .SelectMany(branch => branch.Items)
            .Select(item => item.Product.Id)
            .Where(id => id != Guid.Empty)
            .Distinct()];

        Dictionary<Guid, CatalogDiscountFacts> facts = [];
        foreach (Guid productId in productIds)
        {
            Result<CatalogDiscountFacts> fact = await catalogRules.GetAsync(
                productId,
                cart.CustomerId,
                cart.StoreId,
                bearer,
                cancellationToken);
            if (fact.IsSuccess)
            {
                facts[productId] = fact.Value;
            }
        }

        IReadOnlyList<Guid> customerCategories = [];
        IReadOnlyList<Guid> storeCategories = [];
        if (cart.CustomerId != Guid.Empty)
        {
            Result<CustomerDiscountFacts> audience = await customerRules.GetAsync(
                cart.CustomerId,
                cart.StoreId,
                bearer,
                cancellationToken);
            if (audience.IsSuccess)
            {
                customerCategories = audience.Value.CustomerCategoryIds;
                storeCategories = audience.Value.StoreCategoryIds;
            }
        }

        var previewLines = new List<CartPricePreviewLine>();
        var previewItemIds = new List<Guid>();
        foreach (CartVendorBranchResponse branch in cart.VendorBranches)
        {
            foreach (CartItemResponse item in branch.Items)
            {
                if (!facts.TryGetValue(item.Product.Id, out CatalogDiscountFacts? fact))
                {
                    continue;
                }

                int quantity = item.Quantity > 0 ? item.Quantity : 1;
                int pieces = fact.PiecesPerCarton > 0 ? fact.PiecesPerCarton : 1;
                previewLines.Add(new CartPricePreviewLine(
                    item.Product.Id,
                    item.UnitPriceMinorUnits,
                    quantity,
                    pieces,
                    fact.CategoryIds,
                    branch.VendorId == Guid.Empty ? null : branch.VendorId));
                previewItemIds.Add(item.Id);
            }
        }

        Dictionary<Guid, decimal> discountPercents = [];
        if (previewLines.Count > 0)
        {
            Result<IReadOnlyList<CartPricePreviewResult>> preview = await discounts.PreviewPricesAsync(
                cart.CustomerId == Guid.Empty ? null : cart.CustomerId,
                customerCategories,
                storeCategories,
                previewLines,
                bearer,
                cancellationToken);
            if (preview.IsSuccess)
            {
                IReadOnlyList<CartPricePreviewResult> results = preview.Value;
                int count = Math.Min(results.Count, previewItemIds.Count);
                for (int i = 0; i < count; i++)
                {
                    discountPercents[previewItemIds[i]] = results[i].DiscountPercent;
                }
            }
        }

        CartVendorBranchResponse[] branches = [.. cart.VendorBranches.Select(branch =>
        {
            CartItemResponse[] items = [.. branch.Items.Select(item =>
            {
                decimal taxPercent = facts.TryGetValue(item.Product.Id, out CatalogDiscountFacts? fact)
                    ? fact.TaxPercent
                    : 0m;
                decimal discountPercent = discountPercents.GetValueOrDefault(item.Id);
                return item with
                {
                    Price = CartPriceRefs.FromListed(
                        item.Price.Id,
                        item.UnitPriceMinorUnits,
                        taxPercent,
                        discountPercent)
                };
            })];
            return branch with { Items = items };
        })];

        return WithTotals(cart, branches);
    }

    private static CartResponse WithTotals(CartResponse cart, IReadOnlyList<CartVendorBranchResponse> branches)
    {
        CartVendorBranchResponse[] priced = [.. branches.Select(branch =>
        {
            CartDisplayPrices totals = CartDisplayTotals.Sum(branch.Items);
            return branch with
            {
                Price = totals.Price,
                BasePrice = totals.BasePrice,
                DiscountPrice = totals.DiscountPrice,
                FinalPrice = totals.FinalPrice
            };
        })];
        CartDisplayPrices cartTotals = CartDisplayTotals.Sum(priced.SelectMany(branch => branch.Items));
        return cart with
        {
            VendorBranches = priced,
            Price = cartTotals.Price,
            BasePrice = cartTotals.BasePrice,
            DiscountPrice = cartTotals.DiscountPrice,
            FinalPrice = cartTotals.FinalPrice
        };
    }
}
