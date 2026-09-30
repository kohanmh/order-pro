using OrderPro.Modules.Pricing.Domain.Vendors;

namespace OrderPro.Modules.Pricing.UnitTests.Vendors;

public sealed class VendorTests
{
    [Fact]
    public void Create_uppercases_code_and_archive_deactivates()
    {
        var now = new DateTime(2026, 9, 30, 8, 0, 0, DateTimeKind.Utc);
        var vendor = Vendor.Create(" Acme ", "acme", now);

        Assert.Equal("Acme", vendor.Name);
        Assert.Equal("ACME", vendor.Code);
        Assert.True(vendor.IsActive);

        vendor.Archive();
        Assert.False(vendor.IsActive);
    }

    [Fact]
    public void Branch_requires_vendor()
    {
        Assert.True(VendorBranch.Create(Guid.Empty, "Main", "main").IsFailure);
        VendorBranch branch = VendorBranch.Create(Guid.NewGuid(), " Main ", "main").Value;
        Assert.Equal("MAIN", branch.Code);
        branch.Archive();
        Assert.False(branch.IsActive);
    }
}
