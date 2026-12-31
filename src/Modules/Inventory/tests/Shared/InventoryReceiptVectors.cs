using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.CreateCycleCount;
using OrderPro.Modules.Inventory.Application.CycleCounts.Commands.PostCycleCount;
using OrderPro.Modules.Inventory.Application.Lots.Commands.CreateLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.ReleaseReturnLot;
using OrderPro.Modules.Inventory.Application.Lots.Commands.SetLotQuality;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.CreatePurchaseReceipt;
using OrderPro.Modules.Inventory.Application.PurchaseReceipts.Commands.PostPurchaseReceipt;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.CreateStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.DispatchStockTransfer;
using OrderPro.Modules.Inventory.Application.Transfers.Commands.ReceiveStockTransfer;

namespace OrderPro.Modules.Inventory.Testing;

internal static class InventoryReceiptVectors
{
    internal static readonly Guid Target = Guid.Parse("11111111-1111-1111-1111-111111111111");
    internal static readonly Guid Related = Guid.Parse("22222222-2222-2222-2222-222222222222");
    internal static readonly Guid Actor = Guid.Parse("33333333-3333-3333-3333-333333333333");
    internal static readonly Guid Resource = Guid.Parse("44444444-4444-4444-4444-444444444444");
    internal static readonly DateTime Date = new(2026, 1, 2, 10, 44, 7, DateTimeKind.Utc);
    internal const string RowVersion = "AQIDBAUGBwg=";

    // Captured by executing the original handlers at 6e912e16 with the inputs below.
    internal static readonly IReadOnlyDictionary<string, (string Operation, string Current, string Invariant, string Persian)> Fingerprints =
        new Dictionary<string, (string, string, string, string)>(StringComparer.Ordinal)
        {
            [nameof(CreateCycleCountCommand)] = ("create_count",
                "v2:g+xehxh2DkM60rvG84r6Nd/KZ3DJKLFa3Iispg+KN0o=",
                "821EFD241889FE971B03737000AC5EDC0382FE82768B1000A50CE3D8074211A8",
                "D31AC58853E6255061669FB6FD1C8C5B31C9ECBD1EF1E5C4E57E622565EC5E1B"),
            [nameof(PostCycleCountCommand)] = ("post_count",
                "v2:ckiffey/pv1Eo+kDOkgKkhNnvLwpuk9Ec7cFbjd2Yis=",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5"),
            [nameof(CreateLotCommand)] = ("create_lot",
                "v2:5UEDA0Y5LVcEWsAeU3t9xi5w12Sgl1GnACHUBOTUHZY=",
                "E8AE60D7AF77242F36843908C793D4759FEA8E54AA869225251926BF5B9A744C",
                "98E10E67A9AEE7FBFEB4D99508DDC9E2F3D96AF2D3990E2DA8481F293A49540B"),
            [nameof(ReleaseReturnLotCommand)] = ("release_return_lot",
                "v2:8mZWFb4Of3SGo2CuRxHxA4eA2NiCf+/RkokgmAq1chk=",
                "7F90B91198479854617958DC3094D51DE87FC46B5FAD19E641BACADB360D4B59",
                "7F90B91198479854617958DC3094D51DE87FC46B5FAD19E641BACADB360D4B59"),
            [nameof(SetLotQualityCommand)] = ("lot_quality",
                "v2:AQjQ4N0Olq7kRxYrIu4w51zGXwKb+LrCsWebij3kHmo=",
                "F700A8A840F56537B9C06D6013D3A407FC5F8CE5756456C017F22CB03DA2CFBB",
                "F700A8A840F56537B9C06D6013D3A407FC5F8CE5756456C017F22CB03DA2CFBB"),
            [nameof(CreatePurchaseReceiptCommand)] = ("create_receipt",
                "v2:VAVRZaUgZId4AyiuuAWSqQ2ANFK9FyuCerQ645Rox9s=",
                "411632BA48687BFBE14AEC2C0ECD508370997004F201E42654B60FE55CBF357B",
                "CB68BA4B43645C46B1CB1A9680723CCCFF172F5E7F3C86703C6C715C053EE5ED"),
            [nameof(PostPurchaseReceiptCommand)] = ("post_receipt",
                "v2:ckiffey/pv1Eo+kDOkgKkhNnvLwpuk9Ec7cFbjd2Yis=",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5"),
            [nameof(CreateStockTransferCommand)] = ("create_transfer",
                "v2:Ey1QwdxkJsqqrdS7Vh7PZJrqXVZIL0bywBmAJj5FUk8=",
                "906F9048249A847B214A6DBBF90111288848ABEE274298C7FD472A47FD1C4D6B",
                "ED023B6FD95717C9B9904E9A9A4D968F202FD118806ED9D077BE415F70042EFC"),
            [nameof(DispatchStockTransferCommand)] = ("dispatch_transfer",
                "v2:ckiffey/pv1Eo+kDOkgKkhNnvLwpuk9Ec7cFbjd2Yis=",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5"),
            [nameof(ReceiveStockTransferCommand)] = ("receive_transfer",
                "v2:ckiffey/pv1Eo+kDOkgKkhNnvLwpuk9Ec7cFbjd2Yis=",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5",
                "BAFDE89C041E1756082B933AAF16CAD8E65DEC48DE748479352F657E89DD6DA5"),
        };

    internal static object[] Commands(string key, bool changed = false, Guid? actor = null)
    {
        Guid user = actor ?? Actor;
        Guid id = changed ? Related : Target;
        string name = changed ? "OTHER" : "REF-1";
        var packed = DateOnly.FromDateTime(Date);
        return
        [
            new CreateCycleCountCommand(user, name, Related, Date, [new(Related, 10.50m, "count"), new(Target, 2.25m, "sample")], key),
            new PostCycleCountCommand(id, RowVersion, key),
            new CreateLotCommand(user, Related, Target, name, packed, packed.AddMonths(3), 3.25m, 1.75m, "supplier", key),
            new ReleaseReturnLotCommand(user, id, " inspection ", "sellable", RowVersion, key),
            new SetLotQualityCommand(user, id, "qUaRaNtInE", "reason", RowVersion, key),
            new CreatePurchaseReceiptCommand(user, name, Related, Target, "supplier", Date,
                [new(Related, 9.50m, "LOT-B", packed, packed.AddMonths(3), 2.25m), new(Target, 1.75m, "LOT-A", null, null, 3.25m)], key),
            new PostPurchaseReceiptCommand(user, id, RowVersion, key),
            new CreateStockTransferCommand(user, name, Target, Related, [new(Related, Target, 3.25m), new(Target, null, 1.50m)], key),
            new DispatchStockTransferCommand(id, RowVersion, key),
            new ReceiveStockTransferCommand(id, RowVersion, key)
        ];
    }
}
