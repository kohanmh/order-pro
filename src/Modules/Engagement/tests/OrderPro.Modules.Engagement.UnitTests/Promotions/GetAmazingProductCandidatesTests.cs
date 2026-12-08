using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetAmazingProductCandidates;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Promotions;

public sealed class GetAmazingProductCandidatesTests
{
    [Fact]
    public void BuildResponse_ranks_unique_products_and_preserves_combo_quantities()
    {
        var sharedProductId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var comboProductId = Guid.Parse("10000000-0000-0000-0000-000000000002");
        AmazingDiscountCandidate[] candidates =
        {
            Candidate(
                Guid.Parse("20000000-0000-0000-0000-000000000001"),
                DiscountCategory.Product,
                10,
                [3],
                new Dictionary<Guid, int> { [sharedProductId] = 0 }),
            Candidate(
                Guid.Parse("20000000-0000-0000-0000-000000000002"),
                DiscountCategory.Combo,
                15,
                [],
                new Dictionary<Guid, int>
                {
                    [sharedProductId] = 3,
                    [comboProductId] = 2
                })
        };

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates);

        Assert.Equal([sharedProductId, comboProductId], response.ProductIds);
        AmazingComboCandidateResponse combo = Assert.Single(response.ComboCandidates);
        Assert.Equal([3, 2], combo.Products.Select(product => product.Quantity));
    }

    [Fact]
    public void BuildResponse_limits_product_candidates_to_one_hundred()
    {
        AmazingDiscountCandidate[] candidates =
        [
            .. Enumerable.Range(1, 101).Select(index => Candidate(
                Guid.NewGuid(),
                DiscountCategory.Product,
                index,
                [],
                new Dictionary<Guid, int> { [Guid.NewGuid()] = 0 }))
        ];

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates);

        Assert.Equal(100, response.ProductIds.Count);
    }

    [Fact]
    public void BuildResponse_pages_ranked_products_with_metadata()
    {
        Guid[] productIds = [.. Enumerable.Range(1, 25).Select(_ => Guid.NewGuid())];
        AmazingDiscountCandidate[] candidates =
        [
            .. productIds.Select((productId, index) => Candidate(
                Guid.NewGuid(),
                DiscountCategory.Product,
                1000 - index,
                [],
                new Dictionary<Guid, int> { [productId] = 0 }))
        ];

        AmazingProductCandidatesResponse secondPage =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates, page: 2, pageSize: 10);
        AmazingProductCandidatesResponse lastPage =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates, page: 3, pageSize: 10);

        Assert.Equal(productIds.Skip(10).Take(10), secondPage.ProductIds);
        Assert.Equal(2, secondPage.Page);
        Assert.Equal(10, secondPage.PageSize);
        Assert.Equal(25, secondPage.TotalCount);
        Assert.True(secondPage.HasNextPage);
        Assert.Equal(productIds.Skip(20), lastPage.ProductIds);
        Assert.False(lastPage.HasNextPage);
    }

    [Fact]
    public void BuildResponse_store_filter_runs_before_paging_so_eligible_candidates_fill_the_page()
    {
        Guid[] productIds = [.. Enumerable.Range(1, 25).Select(_ => Guid.NewGuid())];
        AmazingDiscountCandidate[] candidates =
        [
            .. productIds.Select((productId, index) => Candidate(
                Guid.NewGuid(),
                DiscountCategory.Product,
                1000 - index,
                [],
                new Dictionary<Guid, int> { [productId] = 0 }))
        ];
        // The 15 top-ranked products have no valid offer in this store.
        var eligible = productIds.Skip(15).ToHashSet();

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(
                candidates, eligible, page: 1, pageSize: 10);

        Assert.Equal(productIds.Skip(15), response.ProductIds);
        Assert.Equal(10, response.TotalCount);
        Assert.False(response.HasNextPage);
    }

    [Fact]
    public void BuildResponse_filters_store_offers_before_limiting_candidates()
    {
        var eligibleProductId = Guid.NewGuid();
        AmazingDiscountCandidate[] candidates = Enumerable.Range(1, 100).Select(index => Candidate(
                Guid.NewGuid(),
                DiscountCategory.Product,
                1000 - index,
                [],
                new Dictionary<Guid, int> { [Guid.NewGuid()] = 0 }))
            .Append(Candidate(Guid.NewGuid(), DiscountCategory.Product, 1, [],
                new Dictionary<Guid, int> { [eligibleProductId] = 0 }))
            .ToArray();

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(
                candidates, new HashSet<Guid> { eligibleProductId });

        Assert.Equal([eligibleProductId], response.ProductIds);
    }

    [Fact]
    public void Branch_filter_keeps_product_ranked_after_one_hundred_other_branch_products()
    {
        var branchProduct = Guid.NewGuid();
        AmazingDiscountCandidate[] candidates =
        [
            .. Enumerable.Range(1, 110).Select(index => Candidate(
                Guid.NewGuid(), DiscountCategory.Product, 1000 - index, [],
                new Dictionary<Guid, int> { [Guid.NewGuid()] = 0 })),
            Candidate(Guid.NewGuid(), DiscountCategory.Product, 1, [],
                new Dictionary<Guid, int> { [branchProduct] = 0 })
        ];

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(
                candidates, new HashSet<Guid> { branchProduct }, page: 1, pageSize: 100);

        Assert.Equal([branchProduct], response.ProductIds);
        Assert.Equal(1, response.TotalCount);
    }

    [Fact]
    public void Branch_filter_keeps_combo_with_existing_prerequisite_in_another_store_branch()
    {
        var currentBranchProduct = Guid.NewGuid();
        var otherBranchProduct = Guid.NewGuid();
        AmazingDiscountCandidate combo = Candidate(Guid.NewGuid(), DiscountCategory.Combo, 15, [],
            new Dictionary<Guid, int>
            {
                [currentBranchProduct] = 2,
                [otherBranchProduct] = 1
            });

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(
                [combo], new HashSet<Guid> { currentBranchProduct },
                comboEligibleProductIds: new HashSet<Guid> { currentBranchProduct, otherBranchProduct });

        Assert.Equal([currentBranchProduct], response.ProductIds);
        Assert.Single(response.ComboCandidates);
    }

    [Fact]
    public void BuildResponse_emits_carton_percent_volume_candidates_with_tiers_and_open_targeting()
    {
        var targetedProductId = Guid.NewGuid();
        var volumeId = Guid.Parse("30000000-0000-0000-0000-000000000001");
        var openVolumeId = Guid.Parse("30000000-0000-0000-0000-000000000002");
        AmazingDiscountCandidate[] candidates =
        [
            Candidate(
                volumeId,
                DiscountCategory.Volume,
                5,
                PromotionValueKind.Percent,
                DiscountQuantityUnit.Carton,
                minimumQuantity: 2,
                tierValues: [],
                tiers:
                [
                    new AmazingDiscountTierCandidate(1.5m, 2.5m, 1000, 8),
                    new AmazingDiscountTierCandidate(2.5m, null, 2000, 12)
                ],
                products: new Dictionary<Guid, int> { [targetedProductId] = 0 }),
            Candidate(
                openVolumeId,
                DiscountCategory.Volume,
                10,
                PromotionValueKind.Percent,
                DiscountQuantityUnit.Carton,
                minimumQuantity: 3,
                tierValues: [],
                tiers: [],
                products: new Dictionary<Guid, int>())
        ];

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates);

        Assert.Equal(2, response.CartonVolumeCandidates.Count);
        AmazingCartonVolumeCandidateResponse targeted = response.CartonVolumeCandidates
            .Single(candidate => candidate.DiscountId == volumeId);
        Assert.Equal([targetedProductId], targeted.ProductIds);
        Assert.Equal(2, targeted.Tiers.Count);
        Assert.Equal(8, targeted.Tiers[0].Value);
        Assert.True(targeted.IsPercentReward);
        AmazingCartonVolumeCandidateResponse open = response.CartonVolumeCandidates
            .Single(candidate => candidate.DiscountId == openVolumeId);
        Assert.Empty(open.ProductIds);
        AmazingCartonVolumeTierResponse singleTier = Assert.Single(open.Tiers);
        Assert.Equal(3, singleTier.MinQuantity);
        Assert.Equal(10, singleTier.Value);
        Assert.True(open.IsPercentReward);
    }

    [Fact]
    public void BuildResponse_emits_carton_fixed_volume_candidates_and_ignores_piece_unit()
    {
        var fixedId = Guid.Parse("30000000-0000-0000-0000-000000000010");
        AmazingDiscountCandidate[] candidates =
        [
            Candidate(
                fixedId,
                DiscountCategory.Volume,
                50_000,
                PromotionValueKind.Fixed,
                DiscountQuantityUnit.Carton,
                minimumQuantity: 1,
                tierValues: [],
                tiers: [new AmazingDiscountTierCandidate(1.00m, null, 0, 50_000)],
                products: new Dictionary<Guid, int>()),
            Candidate(Guid.NewGuid(), DiscountCategory.Volume, 10, PromotionValueKind.Percent,
                DiscountQuantityUnit.Piece, 1, [], [], new Dictionary<Guid, int>())
        ];

        AmazingProductCandidatesResponse response =
            GetAmazingProductCandidatesQueryHandler.BuildResponse(candidates);

        AmazingCartonVolumeCandidateResponse fixedCandidate = Assert.Single(response.CartonVolumeCandidates);
        Assert.Equal(fixedId, fixedCandidate.DiscountId);
        Assert.False(fixedCandidate.IsPercentReward);
        Assert.Equal(50_000, Assert.Single(fixedCandidate.Tiers).Value);
    }

    private static AmazingDiscountCandidate Candidate(
        Guid discountId,
        DiscountCategory category,
        decimal value,
        IReadOnlyList<decimal> tierValues,
        IReadOnlyDictionary<Guid, int> products) =>
        Candidate(
            discountId,
            category,
            value,
            PromotionValueKind.Percent,
            DiscountQuantityUnit.Piece,
            0,
            tierValues,
            [],
            products);

    private static AmazingDiscountCandidate Candidate(
        Guid discountId,
        DiscountCategory category,
        decimal value,
        PromotionValueKind valueKind,
        DiscountQuantityUnit quantityUnit,
        int minimumQuantity,
        IReadOnlyList<decimal> tierValues,
        IReadOnlyList<AmazingDiscountTierCandidate> tiers,
        IReadOnlyDictionary<Guid, int> products) =>
        new(
            discountId,
            discountId.ToString(),
            category,
            valueKind,
            quantityUnit,
            value,
            0,
            null,
            minimumQuantity,
            tierValues,
            tiers,
            products);
}
