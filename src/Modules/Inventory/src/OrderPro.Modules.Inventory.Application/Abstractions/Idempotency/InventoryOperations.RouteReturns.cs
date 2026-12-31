using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.Modules.Inventory.Application.RouteReturns.Commands.ApplyRouteReturn;

namespace OrderPro.Modules.Inventory.Application.Abstractions.Idempotency;

internal static partial class InventoryOperations
{
    internal static RouteReturnEvidence RouteReturn(ApplyRouteReturnCommand request, string lotNumber)
    {
        VersionedBusinessFingerprint fingerprint = BusinessIdempotencyFingerprint.UpgradeDelimitedV1(true,
            request.RouteId, request.ShipmentItemId, request.ReservationId,
            lotNumber, request.SellableQuantity, request.DamagedQuantity);
        return new(fingerprint.Current, stored => fingerprint.Matches(stored.TrimEnd(' ')));
    }

    // Route returns identify a reconciliation in their business ledger. They do not reserve a shared receipt.
    internal sealed record RouteReturnEvidence(string Current, Func<string, bool> Matches);
}
