using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.ArchiveVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.CreateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.SetVendorPriceActivation;
using OrderPro.Modules.Pricing.Application.VendorPrices.Commands.UpdateVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

namespace OrderPro.Modules.Pricing.Testing;

internal static class PricingReceiptVectors
{
    internal static readonly Guid Target = Guid.Parse("11111111-1111-1111-1111-111111111111");
    internal static readonly Guid Related = Guid.Parse("22222222-2222-2222-2222-222222222222");
    internal static readonly Guid Actor = Guid.Parse("33333333-3333-3333-3333-333333333333");
    internal static readonly Guid ResourceId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    internal static readonly DateTime Starts = new(2026, 2, 3, 10, 22, 14, DateTimeKind.Utc);
    internal const string RowVersion = "AQIDBAUGBwg=";

    // Captured by executing the original handlers at 6e912e16 with the inputs below.
    internal static readonly IReadOnlyDictionary<string, (string Current, string Invariant, string Persian)> Fingerprints =
        new Dictionary<string, (string, string, string)>(StringComparer.Ordinal)
        {
            [nameof(ArchiveVendorBranchCommand)] = (
                "v2:EymkRLSrw/4AWv7VFh0yA1m/OQuZ+h+3PlB0sikLpXM=",
                "7776ac76d50ad7550718f4e4c30bed4cba73e6613c40c2b59a90bd0982d3823f",
                "7776ac76d50ad7550718f4e4c30bed4cba73e6613c40c2b59a90bd0982d3823f"),
            [nameof(ArchiveVendorCommand)] = (
                "v2:gNlHemvxRDt8vax53NKua/rI3W/CE3cyZ/SPjUgw/Y8=",
                "2aff842dfc4f5f9f02fe5396348c90be51164aa70e38c0fd986b0077663559e9",
                "2aff842dfc4f5f9f02fe5396348c90be51164aa70e38c0fd986b0077663559e9"),
            [nameof(ArchiveVendorProductCommand)] = (
                "v2:64CAsjDGlbl1WPSlP4cxDtehmzBUKw7nDrYvs5+SsHI=",
                "fb8f0f092f0b0f31f5d90518bcf98b17687f01c29e8d3f8f686612c2f763b1a9",
                "fb8f0f092f0b0f31f5d90518bcf98b17687f01c29e8d3f8f686612c2f763b1a9"),
            [nameof(CreateVendorBranchCommand)] = (
                "v2:qsEhf98JuW3Ls7hr2kZfvQjsQvu2d6tNehnhRNo4dks=",
                "c1c22af9056c0d2d2ed2ac27b4f6ab699d5a0962d463ebc5d5ae4abe26607da0",
                "c1c22af9056c0d2d2ed2ac27b4f6ab699d5a0962d463ebc5d5ae4abe26607da0"),
            [nameof(CreateVendorCommand)] = (
                "v2:v91+hIdV3Lx0YgKLNFD8gJTVVSciIAlrVR8gPFMSU8A=",
                "74c8a14cf29feceb0a5a385ea6c2f6659f196aaea1cf07632d3a2c8425ba0026",
                "74c8a14cf29feceb0a5a385ea6c2f6659f196aaea1cf07632d3a2c8425ba0026"),
            [nameof(CreateVendorPriceCommand)] = (
                "v2:qk3fM3ec0250IFOpP3zQkFDH1W+PPxT74mji+RZO1sA=",
                "938029d260da4cf8392ae78a47d948acc88f62c4c87824a3e07c01f6553f821c",
                "23355df3e2f8a7c4be3fbf0dcf379b6732596b0c5f2fb65ca887d1dd6c4159c9"),
            [nameof(CreateVendorProductCommand)] = (
                "v2:Z99N1C3nxFVh0BPZpgLnEGkya1F7BfeoOZwZxqyUknk=",
                "3832cf852ef4988c75aec05840f248e703284c1e0d11402a14f161e551200ec9",
                "3832cf852ef4988c75aec05840f248e703284c1e0d11402a14f161e551200ec9"),
            [nameof(SetVendorPriceActivationCommand)] = (
                "v2:CQGbWG+IsHP7M9Y8eqAkQGfJYGOXezgmUO3Lvn8Wy2U=",
                "3cd3e481cfdd4dad421b45b8abb8c8650c300f386e90749f7e253189b3267054",
                "3cd3e481cfdd4dad421b45b8abb8c8650c300f386e90749f7e253189b3267054"),
            [nameof(UpdateVendorBranchCommand)] = (
                "v2:ttW5gY9rH4OtbortDD5NFtdDauVgr4VnY8FcDxmpSk4=",
                "7c1b8e736c76f3e7cf742ff086716b4d089d0b321a166bc37e94c944c5dadef8",
                "7c1b8e736c76f3e7cf742ff086716b4d089d0b321a166bc37e94c944c5dadef8"),
            [nameof(UpdateVendorCommand)] = (
                "v2:bZ0JIM9Wuz8jttuBlXFgCqA3x8yLmya4318R2K33ZHM=",
                "2f8edd5555bc4e6611c4fea39eb2e095dafe5144231eaf85c4aecd132a6e9191",
                "2f8edd5555bc4e6611c4fea39eb2e095dafe5144231eaf85c4aecd132a6e9191"),
            [nameof(UpdateVendorPriceCommand)] = (
                "v2:uSivge5Erjjp66vedr2zdgaqJAIfxpcgIwQGkyWMNyM=",
                "4bd7dc0e7677e68e0cf24962620e68e9d5ad3e56a33ee3969534d2ed4a9acb6c",
                "c50a9ff171dfea43993df6db7d985947ec48e1e82abda971ee928944f2a8ed20"),
            [nameof(UpdateVendorProductCommand)] = (
                "v2:GzERxKqi/QRrIscxqD4N49rKv+Kq/i7662TjoLhSHQw=",
                "e21d9053496b1b4455343abff283f5dba1524260117b5babeda6152f6243d7c4",
                "e21d9053496b1b4455343abff283f5dba1524260117b5babeda6152f6243d7c4"),
        };

    internal static object[] Commands(string key, bool changed = false, Guid? actor = null)
    {
        Guid caller = actor ?? Actor;
        Guid id = changed ? Related : Target;
        string name = changed ? "Vendor changed" : "Vendor | نمونه";
        string sku = changed ? "SKU-NEW" : " SKU ";
        Guid[] methods = [Related, Guid.Empty, Target, Related];
        return
        [
            new ArchiveVendorBranchCommand(id, RowVersion, key),
            new ArchiveVendorCommand(id, RowVersion, key),
            new ArchiveVendorProductCommand(id, RowVersion, key),
            new CreateVendorBranchCommand(Related, name, "BR-1", key, "555", " Main ", false, methods, [Target]),
            new CreateVendorCommand(name, "V-1", key, "555", " Main ", "E-1", "vendors/image.png", false),
            new CreateVendorPriceCommand(Related, 2, changed ? 23.25m : 21.25m, 9.10m, Starts, key, caller, Target,
                Related, Starts.AddDays(2), false, caller),
            new CreateVendorProductCommand(Target, Related, Target, key, sku, 2, false),
            new SetVendorPriceActivationCommand(id, false, RowVersion, key, caller),
            new UpdateVendorBranchCommand(id, Related, name, "BR-1", false, RowVersion, key, "555", " Main ", methods, [Target]),
            new UpdateVendorCommand(id, name, "V-1", false, RowVersion, key, "555", " Main ", "E-1", "vendors/image.png"),
            new UpdateVendorPriceCommand(id, Related, 2, 21.25m, 9.10m, Starts, false, RowVersion, key, caller,
                Target, Related, Starts.AddDays(2), caller),
            new UpdateVendorProductCommand(id, Related, Target, false, 2, RowVersion, key, sku)
        ];
    }
}
