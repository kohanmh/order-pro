namespace OrderPro.Modules.Pricing.Domain.VendorProducts;

public interface IVendorProductCommandRepository : IGenericCommandRepository<VendorProduct, Guid>
{

    Task<IReadOnlyList<VendorProduct>> GetByIdsForUpdateAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorProduct>> GetByBranchProductPairsForUpdateAsync(
        IReadOnlyCollection<(Guid VendorBranchId, Guid ProductId)> pairs,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Guid>> GetPairOwnersAsync(
        IReadOnlyCollection<(Guid VendorBranchId, Guid ProductId)> pairs,
        CancellationToken cancellationToken = default);


    Task<IReadOnlySet<Guid>> GetExistingIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsForBranchAndProductAsync(
        Guid vendorBranchId,
        Guid productId,
        Guid? excludeId,
        CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(VendorProduct vendorProduct, byte[] rowVersion);
}
