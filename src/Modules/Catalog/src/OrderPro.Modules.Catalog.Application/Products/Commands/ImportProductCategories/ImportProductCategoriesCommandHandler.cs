using OrderPro.Modules.Catalog.Domain.Categories;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.Domain.Products.ProductCategoryMemberships;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;

namespace OrderPro.Modules.Catalog.Application.Products.Commands.ImportProductCategories;

internal sealed class ImportProductCategoriesCommandHandler(
    IProductCommandRepository productRepository,
    ICategoryCommandRepository categoryRepository,
    IUnitOfWork unitOfWork) : ICommandHandler<ImportProductCategoriesCommand, ImportProductCategoriesResult>
{
    public async Task<Result<ImportProductCategoriesResult>> Handle(
        ImportProductCategoriesCommand request,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ImportProductCategoryItem> items = request.Items;
        if (items.Count == 0)
        {
            return Result.Failure<ImportProductCategoriesResult>(ProductErrors.CategoryMembershipEmptySelection);
        }

        var results = new ImportProductCategoryItemResult[items.Count];

        Guid[] membershipIds = [.. items.Select(item => item.Id).Distinct()];
        (Guid ProductId, Guid CategoryId)[] pairs =
        [
            .. items
                .Select(item => (item.ProductId, item.CategoryId))
                .Distinct()
        ];

        Guid[] productIds = [.. items.Select(item => item.ProductId).Distinct()];
        Guid[] categoryIds = [.. items.Select(item => item.CategoryId).Distinct()];

        var byId = (await productRepository.GetCategoryMembershipsByIdsAsync(membershipIds, cancellationToken))
            .ToDictionary(x => x.Id);

        var byPair = (await productRepository.GetCategoryMembershipsByPairsAsync(pairs, cancellationToken))
            .GroupBy(x => (x.ProductId, x.CategoryId))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (ProductCategoryMembership membership in byPair.Values)
        {
            byId.TryAdd(membership.Id, membership);
        }

        IReadOnlySet<Guid> existingProductIds =
            await productRepository.GetExistingIdsAsync(productIds, cancellationToken);
        IReadOnlySet<Guid> existingCategoryIds =
            await categoryRepository.GetExistingIdsAsync(categoryIds, cancellationToken);

        var claimedPairs = new HashSet<(Guid ProductId, Guid CategoryId)>();
        var writtenIndexes = new List<int>();

        for (int i = 0; i < items.Count; i++)
        {
            ImportProductCategoryItem item = items[i];
            Result<bool> apply = item.Action == ImportProductCategoryActions.Archive
                ? ApplyArchive(item, byId, byPair)
                : ApplyUpsert(
                    item,
                    byId,
                    byPair,
                    existingProductIds,
                    existingCategoryIds,
                    claimedPairs);

            if (apply.IsFailure)
            {
                results[i] = new ImportProductCategoryItemResult(item.Id, false, apply.Error.Code);
                continue;
            }

            results[i] = new ImportProductCategoryItemResult(item.Id, true);
            if (apply.Value)
            {
                writtenIndexes.Add(i);
            }
        }

        if (writtenIndexes.Count == 0)
        {
            return new ImportProductCategoriesResult(results);
        }

        Result saveResult = await unitOfWork.SaveAsync(
            ProductErrors.ConcurrencyConflict,
            ProductErrors.CategoryMembershipAlreadyExists,
            cancellationToken);

        if (saveResult.IsFailure)
        {
            foreach (int index in writtenIndexes)
            {
                results[index] = new ImportProductCategoryItemResult(
                    items[index].Id,
                    false,
                    saveResult.Error.Code);
            }
        }

        return new ImportProductCategoriesResult(results);
    }

    private Result<bool> ApplyArchive(
        ImportProductCategoryItem item,
        Dictionary<Guid, ProductCategoryMembership> byId,
        Dictionary<(Guid ProductId, Guid CategoryId), ProductCategoryMembership> byPair)
    {
        ProductCategoryMembership? membership = FindExisting(item, byId, byPair);
        if (membership is null)
        {
            return false;
        }

        productRepository.RemoveCategoryMembership(membership);
        byId.Remove(membership.Id);
        byPair.Remove((membership.ProductId, membership.CategoryId));
        return true;
    }

    private Result<bool> ApplyUpsert(
        ImportProductCategoryItem item,
        Dictionary<Guid, ProductCategoryMembership> byId,
        Dictionary<(Guid ProductId, Guid CategoryId), ProductCategoryMembership> byPair,
        IReadOnlySet<Guid> existingProductIds,
        IReadOnlySet<Guid> existingCategoryIds,
        HashSet<(Guid ProductId, Guid CategoryId)> claimedPairs)
    {
        if (FindExisting(item, byId, byPair) is not null)
        {
            return false;
        }

        if (!existingProductIds.Contains(item.ProductId))
        {
            return Result.Failure<bool>(ProductErrors.CategoryMembershipProductNotFound);
        }

        if (!existingCategoryIds.Contains(item.CategoryId))
        {
            return Result.Failure<bool>(ProductErrors.CategoryMembershipCategoryNotFound);
        }

        (Guid ProductId, Guid CategoryId) pair = (item.ProductId, item.CategoryId);
        if (!claimedPairs.Add(pair))
        {
            return Result.Failure<bool>(ProductErrors.CategoryMembershipAlreadyExists);
        }

        Result<ProductCategoryMembership> create = ProductCategoryMembership.Create(
            item.Id,
            item.ProductId,
            item.CategoryId);

        if (create.IsFailure)
        {
            return Result.Failure<bool>(create.Error);
        }

        ProductCategoryMembership membership = create.Value;
        productRepository.InsertCategoryMembership(membership);
        byId[membership.Id] = membership;
        byPair[pair] = membership;
        return true;
    }

    private static ProductCategoryMembership? FindExisting(
        ImportProductCategoryItem item,
        Dictionary<Guid, ProductCategoryMembership> byId,
        Dictionary<(Guid ProductId, Guid CategoryId), ProductCategoryMembership> byPair)
    {
        if (byId.TryGetValue(item.Id, out ProductCategoryMembership? byMembershipId))
        {
            return byMembershipId;
        }

        return byPair.TryGetValue((item.ProductId, item.CategoryId), out ProductCategoryMembership? byMembershipPair)
            ? byMembershipPair
            : null;
    }
}
