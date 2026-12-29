namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class AddCartItemSupplyRevalidationTests
{
    [Fact]
    public void Add_and_reorder_revalidate_the_discovered_offer_identity()
    {
        string add = Read("AddCartItem", "AddCartItemCommandHandler.cs");
        string reorder = Read("AddProductsToCart", "AddProductsToCartCommandHandler.cs");
        string verified = ReadPricing("ResolveVerifiedOfferQuote", "ResolveVerifiedOfferQuoteQueryHandler.cs");

        Assert.Contains("ResolveProductOffersAsync", add);
        Assert.Contains("ResolveVerifiedOfferAsync", add);
        Assert.Contains("quote.VendorBranchId != discoveredOffer.VendorBranchId", add);
        Assert.Contains("quote.VendorId != discoveredOffer.VendorId", add);
        Assert.Contains("ResolveSelectedOfferForCartAsync", reorder);
        Assert.Contains("quote.VendorBranchId != discoveredOffer.VendorBranchId", reorder);
        Assert.Contains("ValidatedCartBranchId", verified);
        Assert.Contains("GetOrderableBranchesAsync", verified);
        Assert.Contains("assignedBranches.Contains(validatedCartBranchId)", verified);
    }

    private static string Read(string folder, string file)
    {
        return ReadFrom(
            "Ordering",
            "OrderPro.Modules.Ordering.Application",
            "Carts",
            "Commands",
            folder,
            file);
    }

    private static string ReadPricing(string folder, string file) =>
        ReadFrom(
            "Pricing",
            "OrderPro.Modules.Pricing.Application",
            "Quotes",
            "Queries",
            folder,
            file);

    private static string ReadFrom(params string[] parts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [
                    dir.FullName,
                    "src",
                    "Modules",
                    parts[0],
                    "src",
                    parts[1],
                    .. parts[2..]
                ]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(string.Join('/', parts));
    }
}
