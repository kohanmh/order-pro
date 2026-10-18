using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.Create;

public sealed record CreateVisitorProfileCommand(
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    bool IsActive) : ICommand<VisitorProfileResponse>;
