using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.ArchiveVendorProductReadModel;

public sealed record ArchiveVendorProductReadModelCommand(
    Guid VendorProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    string VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    long SourceVersion,
    DateTime SourceUpdatedAtUtc) : ICommand;
