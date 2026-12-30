namespace OrderPro.Modules.Pricing.Domain.VendorBranches;

public interface IVendorBranchCommandRepository : IGenericCommandRepository<VendorBranch, Guid>
{
    Task<VendorBranch?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VendorBranch>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> IsCodeTakenAsync(Guid vendorId, string code, Guid? excludeId, CancellationToken cancellationToken = default);
    void SetOriginalRowVersion(VendorBranch branch, byte[] rowVersion);
    Task ReplaceMethodRestrictionsAsync(
        Guid branchId,
        IReadOnlyList<Guid> paymentMethodIds,
        IReadOnlyList<Guid> deliveryMethodIds,
        CancellationToken cancellationToken = default);
}
