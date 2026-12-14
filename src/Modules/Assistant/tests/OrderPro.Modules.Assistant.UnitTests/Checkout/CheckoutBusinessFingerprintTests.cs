using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Checkout;

namespace OrderPro.Modules.Assistant.UnitTests.Checkout;

public sealed class CheckoutBusinessFingerprintTests
{
    [Fact]
    public void Hash_is_stable_across_json_property_order()
    {
        using var leftRequest = JsonDocument.Parse(
            """{"storeId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee","customerId":"dddddddd-dddd-dddd-dddd-dddddddddddd","paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"}""");
        using var rightRequest = JsonDocument.Parse(
            """{"deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","customerId":"dddddddd-dddd-dddd-dddd-dddddddddddd","storeId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"}""");
        using var preview = JsonDocument.Parse(
            """{"cartId":"11111111-1111-1111-1111-111111111111","cartRowVersion":"rv-server","payableMinorUnits":1500,"subtotalMinorUnits":1500,"discountMinorUnits":0,"taxMinorUnits":0,"appliedDiscounts":[],"volumeGifts":[]}""");

        var userId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var cartId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        string left = CheckoutBusinessFingerprintHasher.Compute(
            CheckoutBusinessFingerprintHasher.FromPreview(userId, cartId, leftRequest.RootElement, preview.RootElement));
        string right = CheckoutBusinessFingerprintHasher.Compute(
            CheckoutBusinessFingerprintHasher.FromPreview(userId, cartId, rightRequest.RootElement, preview.RootElement));

        Assert.Equal(left, right);
    }

    [Fact]
    public void Confirm_matches_preview_when_confirm_uses_authoritative_cart_row_version()
    {
        using var previewRequest = JsonDocument.Parse(
            """{"customerId":"dddddddd-dddd-dddd-dddd-dddddddddddd","storeId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee","paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"}""");
        using var preview = JsonDocument.Parse(
            """{"cartId":"11111111-1111-1111-1111-111111111111","cartRowVersion":"rv-server","payableMinorUnits":1500,"subtotalMinorUnits":1400,"discountMinorUnits":100,"taxMinorUnits":0,"appliedDiscounts":[{"code":"SAVE"}],"volumeGifts":[]}""");
        using var confirm = JsonDocument.Parse(
            """{"customerId":"dddddddd-dddd-dddd-dddd-dddddddddddd","storeId":"eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee","paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","cartRowVersion":"rv-server","previewToken":"token","idempotencyKey":"key"}""");

        var userId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var cartId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        string issued = CheckoutBusinessFingerprintHasher.Compute(
            CheckoutBusinessFingerprintHasher.FromPreview(userId, cartId, previewRequest.RootElement, preview.RootElement));
        string confirmHash = CheckoutBusinessFingerprintHasher.Compute(
            CheckoutBusinessFingerprintHasher.FromConfirm(userId, cartId, confirm.RootElement, preview.RootElement));

        Assert.Equal(issued, confirmHash);
    }

    [Fact]
    public void Methods_only_is_not_eligible_for_confirm_token()
    {
        using var request = JsonDocument.Parse("""{"methodsOnly":true}""");
        using var preview = JsonDocument.Parse(
            """{"cartRowVersion":"rv1","quoteCalculated":false,"payableMinorUnits":0}""");

        Assert.False(CheckoutBusinessFingerprintHasher.IsEligibleForConfirmToken(
            request.RootElement,
            preview.RootElement));
    }

    [Fact]
    public void Multiple_vendor_groups_without_a_branch_are_not_eligible_for_a_confirm_token()
    {
        using var request = JsonDocument.Parse(
            """{"paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"}""");
        using var preview = JsonDocument.Parse(
            """{"cartRowVersion":"rv1","quoteCalculated":true,"payableMinorUnits":3000,"vendorGroups":[{"vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff"},{"vendorBranchId":"99999999-9999-9999-9999-999999999999"}]}""");

        Assert.False(CheckoutBusinessFingerprintHasher.IsEligibleForConfirmToken(
            request.RootElement,
            preview.RootElement));
    }

    [Fact]
    public void Explicit_vendor_branch_is_eligible_for_a_confirm_token()
    {
        using var request = JsonDocument.Parse(
            """{"paymentMethodId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","deliveryMethodId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff"}""");
        using var preview = JsonDocument.Parse(
            """{"cartRowVersion":"rv1","quoteCalculated":true,"payableMinorUnits":1500,"vendorGroups":[{"vendorBranchId":"ffffffff-ffff-ffff-ffff-ffffffffffff"}]}""");

        Assert.True(CheckoutBusinessFingerprintHasher.IsEligibleForConfirmToken(
            request.RootElement,
            preview.RootElement));
    }
}
