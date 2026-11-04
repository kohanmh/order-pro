using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Commands.UpdateVisitor;

public sealed record UpdateVisitorProfileCommand(
    Guid VisitorId,
    Guid UserId,
    string Code,
    Guid? SupervisorId,
    Guid? SalesLineId,
    Guid? VendorBranchId,
    decimal? OutSourceId,
    bool IsActive,
    string RowVersion) : ICommand<VisitorProfileResponse>;
