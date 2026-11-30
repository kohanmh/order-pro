using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetActiveBranchProductIds;

public sealed record GetActiveBranchProductIdsQuery(
    IReadOnlyCollection<Guid> VendorBranchIds,
    Guid? VendorId,
    IReadOnlyCollection<Guid>? ProductIds) : IQuery<IReadOnlyList<Guid>>;
