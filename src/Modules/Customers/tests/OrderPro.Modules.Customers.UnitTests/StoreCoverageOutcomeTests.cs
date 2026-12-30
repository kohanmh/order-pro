using System.Text.Json;
using OrderPro.Modules.Customers.Application.Stores.Coverage;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StoreCoverageOutcomeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("null")]
    [InlineData("[")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    [InlineData("""[{"VendorId":"12345678-1234-1234-1234-123456789012","VendorName":"Vendor","BranchId":null,"BranchName":null}]""")]
    public void Invalid_snapshot_is_distinct_from_empty_coverage(string? snapshot)
    {
        Assert.Null(StoreCoverage.ReadRegistration(snapshot));
        Assert.Empty(Assert.IsType<PricingCoverageMatch[]>(StoreCoverage.ReadRegistration("[]")));
    }

    [Fact]
    public void Registration_checks_the_entire_snapshot_and_preserves_original_order()
    {
        PricingCoverageMatch match = new(Guid.NewGuid(), "Vendor", 1, Guid.NewGuid(), "Branch");
        PricingCoverageMatch[] valid = [match, new(Guid.NewGuid(), "Other", 0, null, null)];
        Assert.Equal(valid, StoreCoverage.ReadRegistration(JsonSerializer.Serialize(valid)));
        PricingCoverageMatch[] invalid = [match with { VendorId = Guid.Empty }, match with { VendorName = " " },
            match with { CandidateCount = -1 }, match with { BranchId = null }, match with { BranchId = Guid.Empty }];
        foreach (PricingCoverageMatch item in invalid)
        {
            Assert.Null(StoreCoverage.ReadRegistration(JsonSerializer.Serialize(new[] { match, item })));
        }
        Assert.Empty(StoreCoverage.Read("[null]"));
    }

    [Fact]
    public void One_match_is_connected_and_zero_or_many_are_not()
    {
        var branchId = Guid.NewGuid();
        var vendorId = Guid.NewGuid();
        PricingCoverageMatch matched = new(vendorId, "Inside", 1, branchId, "North");
        PricingCoverageMatch uncovered = new(Guid.NewGuid(), "Outside", 0, Guid.NewGuid(), "Hidden");
        PricingCoverageMatch ambiguous = new(Guid.NewGuid(), "Edge", 2, Guid.NewGuid(), "Also hidden");
        PricingCoverageMatch missingBranch = new(Guid.NewGuid(), "Broken", 1, null, "Missing");

        Assert.True(StoreCoverage.TrySelectBranch(matched, out Guid selected));
        Assert.Equal(branchId, selected);
        Assert.Equal(StoreCoverage.Matched, StoreCoverage.Status(matched));
        Assert.False(StoreCoverage.TrySelectBranch(uncovered, out _));
        Assert.Equal(StoreCoverage.Uncovered, StoreCoverage.Status(uncovered));
        Assert.False(StoreCoverage.TrySelectBranch(ambiguous, out _));
        Assert.Equal(StoreCoverage.Ambiguous, StoreCoverage.Status(ambiguous));
        Assert.False(StoreCoverage.TrySelectBranch(missingBranch, out _));
        Assert.Equal(StoreCoverage.Ambiguous, StoreCoverage.Status(missingBranch));

        IReadOnlyList<StoreCoverageOutcome> outcomes = StoreCoverage.Read(
            JsonSerializer.Serialize<PricingCoverageMatch[]>([matched, uncovered, ambiguous]));
        Assert.Equal(3, outcomes.Count);
        StoreCoverageOutcome connected = Assert.Single(outcomes, item => item.Status == StoreCoverage.Matched);
        Assert.Equal(branchId, connected.BranchId);
        Assert.Equal("North", connected.BranchName);
        Assert.Null(Assert.Single(outcomes, item => item.Status == StoreCoverage.Uncovered).BranchId);
        Assert.Null(Assert.Single(outcomes, item => item.Status == StoreCoverage.Ambiguous).BranchId);
    }

    [Fact]
    public void Deactivate_keeps_the_store_identity_and_location()
    {
        var now = new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc);
        var customerId = Guid.NewGuid();
        Store store = Store.Create(
            customerId, "Shop", "S1", now,
            address: "Address", postalCode: "1234567890", latitude: 35.5m, longitude: 51.5m).Value;

        Assert.True(store.SetActive(false, now.AddMinutes(1)).IsSuccess);
        Assert.False(store.IsActive);
        Assert.Equal(customerId, store.CustomerId);
        Assert.Equal("Shop", store.Name);
        Assert.Equal("Address", store.Address);
        Assert.Equal(35.5m, store.Latitude);
        Assert.Equal(51.5m, store.Longitude);
        Assert.Empty(store.VendorBranches);
        Assert.True(store.SetActive(false, now.AddMinutes(2)).IsSuccess);
        Assert.Equal(now.AddMinutes(1), store.UpdatedAt);
    }
}
