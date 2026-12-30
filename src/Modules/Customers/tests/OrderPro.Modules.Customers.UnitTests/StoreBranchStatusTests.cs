using System.Globalization;
using OrderPro.Modules.Customers.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StoreBranchStatusTests
{
    [Theory]
    [InlineData("0123456789")]
    [InlineData("123456789")]
    public void National_code_matches_both_import_formats(string code)
    {
        StoreBranchStatusRow source = new() { NationalCode = code };
        Assert.Equal(["123456789", "0123456789"], source.NationalCodeVariants());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0000000000")]
    [InlineData("12345678X")]
    [InlineData("")]
    public void Invalid_identifiers_are_not_matched(string? code)
    {
        StoreBranchStatusRow source = new() { NationalCode = code };
        Assert.Empty(source.NationalCodeVariants());
    }

    [Fact]
    public void Four_links_use_the_customer_at_each_destination()
    {
        Dictionary<int, string?> statuses = StoreBranchStatusRow.UniqueStatuses(
            [new(625, "2.101"), new(685, "1.101"), new(836, "1.101")]);
        List<string> actual = [];
        foreach (int code in new[] { 625, 685, 733, 836 })
        {
            VendorBranchLookup branch = new(Guid.NewGuid(), "branch", code.ToString(CultureInfo.InvariantCulture), Guid.NewGuid(), "vendor");
            StoreBranchStatusRow row = new()
            {
                VendorId = branch.VendorId, VendorBranchId = branch.Id,
                OwnerCompanyId = 733, OwnerStatus = "1.101"
            };
            actual.Add(row.Resolve(branch, new HashSet<int?>(), statuses));
        }

        Assert.Equal(["inactive", "active", "active", "active"], actual);
    }

    [Fact]
    public void Missing_duplicate_and_invalid_matches_never_inherit_owner_status()
    {
        VendorBranchLookup branch = new(Guid.NewGuid(), "branch", "625", Guid.NewGuid(), "vendor");
        StoreBranchStatusRow row = new()
        {
            VendorId = branch.VendorId, VendorBranchId = branch.Id,
            OwnerCompanyId = 733, OwnerStatus = "1.101"
        };
        HashSet<int?> none = [];
        Assert.Equal("unknown", row.Resolve(branch, none, StoreBranchStatusRow.UniqueStatuses([])));
        Assert.Equal("unknown", row.Resolve(branch, none, StoreBranchStatusRow.UniqueStatuses([new(625, "3.101")])));
        Assert.Equal("unknown", row.Resolve(branch, none, StoreBranchStatusRow.UniqueStatuses([new(625, "1.101"), new(625, "1.101")])));
        Dictionary<int, string?> valid = StoreBranchStatusRow.UniqueStatuses([new(625, "1.101")]);
        Assert.Equal("unknown", row.Resolve(branch, new HashSet<int?> { 625 }, valid));
        Assert.Equal("unknown", row.Resolve(branch with { VendorId = Guid.NewGuid() }, none, valid));
        Assert.Equal("unknown", row.Resolve(null, none, valid));
    }
}
