namespace OrderPro.Modules.Pricing.UnitTests.Quotes;

public sealed class ResolveActiveSupplyPairsSqlTests
{
    [Fact]
    public void Pair_query_matches_exact_product_branch_vendor_triples()
    {
        string source = ReadHandler();

        Assert.Contains("OPENJSON(@Pairs)", source);
        Assert.Contains("vp.ProductId = pair.ProductId", source);
        Assert.Contains("vp.VendorBranchId = pair.VendorBranchId", source);
        Assert.Contains("vb.VendorId = pair.VendorId", source);
        Assert.DoesNotContain("VendorBranchId IN", source);
        Assert.Contains("ambiguous", source);
    }

    private static string ReadHandler()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Pricing",
                "src",
                "OrderPro.Modules.Pricing.Application",
                "VendorBranches",
                "Queries",
                "ResolveActiveSupplyPairs",
                "ResolveActiveSupplyPairsQueryHandler.cs");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("ResolveActiveSupplyPairsQueryHandler.cs not found.");
    }
}
