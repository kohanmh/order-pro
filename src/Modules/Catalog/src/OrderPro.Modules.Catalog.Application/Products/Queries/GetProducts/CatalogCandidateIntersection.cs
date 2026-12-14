namespace OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;

internal static class CatalogCandidateIntersection
{
    internal static Guid[] Apply(IReadOnlyCollection<Guid> catalogCandidates,
        IEnumerable<Guid> branchEligibleProducts)
    {
        HashSet<Guid> candidateIds = [.. catalogCandidates];
        return [.. branchEligibleProducts.Where(candidateIds.Contains).Distinct()];
    }
}
