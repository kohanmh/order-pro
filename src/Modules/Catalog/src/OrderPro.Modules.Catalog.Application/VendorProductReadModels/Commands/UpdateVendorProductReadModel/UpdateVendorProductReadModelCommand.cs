using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.VendorProductReadModels.Commands.UpdateVendorProductReadModel;

public sealed record UpdateVendorProductReadModelCommand(
    Guid VendorProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    string VendorSku,
    int? MinimumQuantity,
    bool IsActive,
    long SourceVersion,
    DateTime SourceUpdatedAtUtc) : ICommand;
