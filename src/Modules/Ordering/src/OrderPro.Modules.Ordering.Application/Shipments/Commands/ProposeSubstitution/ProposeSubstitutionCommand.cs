using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Commands.ProposeSubstitution;

public sealed record ProposeSubstitutionCommand(
    Guid OrderLineId,
    Guid SubstituteProductId,
    int Quantity,
    long UnitPriceMinorUnits,
    string Reason,
    string IdempotencyKey) : ICommand<ProductSubstitutionResponse>;
