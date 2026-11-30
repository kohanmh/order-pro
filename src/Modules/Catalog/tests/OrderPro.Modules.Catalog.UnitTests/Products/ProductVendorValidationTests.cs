using OrderPro.Modules.Catalog.Application.Products.Commands;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class ProductVendorValidationTests
{
    private static readonly Guid Vendor = Guid.Parse("b9a3e43e-f354-47af-aa04-f9f7ac3e11cf");
    private static readonly Guid OtherVendor = Guid.Parse("5242111e-1218-407b-af89-1b6f15620b86");

    [Fact]
    public void Existing_active_owner_is_accepted_across_multiple_branches()
    {
        Result<Guid> result = ProductVendorValidation.Resolve(Vendor, null,
            [Vendor, Vendor], new HashSet<Guid> { Vendor });

        Assert.True(result.IsSuccess);
        Assert.Equal(Vendor, result.Value);
    }

    [Fact]
    public void Legacy_owner_is_inferred_only_from_one_active_vendor()
    {
        Result<Guid> inferred = ProductVendorValidation.Resolve(null, null,
            [Vendor, Vendor], new HashSet<Guid> { Vendor });
        Result<Guid> ambiguous = ProductVendorValidation.Resolve(null, null,
            [Vendor, OtherVendor], new HashSet<Guid> { Vendor, OtherVendor });

        Assert.Equal(Vendor, inferred.Value);
        Assert.True(ambiguous.IsFailure);
        Assert.Equal("Products.VendorRequired", ambiguous.Error.Code);
    }

    [Fact]
    public void Inactive_or_unknown_vendor_is_rejected()
    {
        Result<Guid> result = ProductVendorValidation.Resolve(null, Vendor, [], new HashSet<Guid>());

        Assert.True(result.IsFailure);
        Assert.Equal("Products.VendorUnavailable", result.Error.Code);
    }

    [Fact]
    public void Offer_owned_by_another_vendor_is_rejected()
    {
        Result<Guid> result = ProductVendorValidation.Resolve(Vendor, null,
            [OtherVendor], new HashSet<Guid> { Vendor, OtherVendor });

        Assert.True(result.IsFailure);
        Assert.Equal("Products.VendorChangeNotAllowed", result.Error.Code);
    }

    [Fact]
    public void Existing_owner_cannot_be_reassigned()
    {
        Result<Guid> result = ProductVendorValidation.Resolve(Vendor, OtherVendor, [],
            new HashSet<Guid> { Vendor, OtherVendor });

        Assert.True(result.IsFailure);
        Assert.Equal("Products.VendorChangeNotAllowed", result.Error.Code);
    }
}
