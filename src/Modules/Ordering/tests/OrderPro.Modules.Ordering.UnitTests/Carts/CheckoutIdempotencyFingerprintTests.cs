using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CheckoutIdempotencyFingerprintTests
{
    [Fact]
    public void Same_checkout_fields_share_fingerprint_including_trimmed_notes()
    {
        var cartId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var payment = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var delivery = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        string left = IdempotencyFingerprint.Compute(new
        {
            CartId = cartId,
            PaymentMethodId = payment,
            DeliveryMethodId = delivery,
            VendorId = (Guid?)null,
            VendorBranchId = (Guid?)null,
            Notes = "  hello  ".Trim()
        });
        string right = IdempotencyFingerprint.Compute(new
        {
            CartId = cartId,
            PaymentMethodId = payment,
            DeliveryMethodId = delivery,
            VendorId = (Guid?)null,
            VendorBranchId = (Guid?)null,
            Notes = "hello"
        });

        Assert.Equal(left, right);
    }

    [Fact]
    public void Different_payment_changes_fingerprint()
    {
        var cartId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var delivery = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

        string left = IdempotencyFingerprint.Compute(new
        {
            CartId = cartId,
            PaymentMethodId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DeliveryMethodId = delivery,
            VendorId = (Guid?)null,
            VendorBranchId = (Guid?)null,
            Notes = ""
        });
        string right = IdempotencyFingerprint.Compute(new
        {
            CartId = cartId,
            PaymentMethodId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            DeliveryMethodId = delivery,
            VendorId = (Guid?)null,
            VendorBranchId = (Guid?)null,
            Notes = ""
        });

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void ReplayOrProceed_returns_resource_when_should_replay()
    {
        var orderId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var decision = new IdempotencyDecision(ShouldReplay: true, ResourceId: orderId, Error: null);

        Result<Guid?> replay = CartIdempotency.ReplayOrProceed(decision);

        Assert.True(replay.IsSuccess);
        Assert.Equal(orderId, replay.Value);
    }
}
