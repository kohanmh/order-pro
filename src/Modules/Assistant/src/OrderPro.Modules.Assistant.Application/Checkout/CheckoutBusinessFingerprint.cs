using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Json;

namespace OrderPro.Modules.Assistant.Application.Checkout;

/// <summary>
/// Stable business fingerprint for assistant checkout preview/confirm.
/// Built from typed fields — never from raw request JSON property order.
/// </summary>
internal sealed record CheckoutBusinessFingerprint(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid CartId,
    string CartRowVersion,
    Guid? VendorId,
    Guid? VendorBranchId,
    Guid? PaymentMethodId,
    Guid? DeliveryMethodId,
    IReadOnlyList<string> CouponCodes,
    IReadOnlyList<CheckoutGiftFingerprint> GiftSelections,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long PayableMinorUnits);

internal sealed record CheckoutGiftFingerprint(
    Guid DiscountId,
    Guid OptionId,
    Guid VendorBranchId);

internal static class CheckoutBusinessFingerprintHasher
{
    internal static string Compute(CheckoutBusinessFingerprint fingerprint)
    {
        var payload = new
        {
            userId = fingerprint.UserId,
            customerId = fingerprint.CustomerId,
            storeId = fingerprint.StoreId,
            cartId = fingerprint.CartId,
            cartRowVersion = NormalizeText(fingerprint.CartRowVersion),
            vendorId = NormalizeGuid(fingerprint.VendorId),
            vendorBranchId = NormalizeGuid(fingerprint.VendorBranchId),
            paymentMethodId = NormalizeGuid(fingerprint.PaymentMethodId),
            deliveryMethodId = NormalizeGuid(fingerprint.DeliveryMethodId),
            couponCodes = fingerprint.CouponCodes
                .Select(NormalizeText)
                .Where(static code => code.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(static code => code, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            giftSelections = fingerprint.GiftSelections
                .Select(static gift => new
                {
                    discountId = gift.DiscountId,
                    optionId = gift.OptionId,
                    vendorBranchId = gift.VendorBranchId
                })
                .OrderBy(static gift => gift.discountId)
                .ThenBy(static gift => gift.optionId)
                .ThenBy(static gift => gift.vendorBranchId)
                .ToArray(),
            subtotalMinorUnits = fingerprint.SubtotalMinorUnits,
            discountMinorUnits = fingerprint.DiscountMinorUnits,
            taxMinorUnits = fingerprint.TaxMinorUnits,
            payableMinorUnits = fingerprint.PayableMinorUnits
        };

        string canonical = JsonSerializer.Serialize(payload, AssistantJson.Web);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    internal static CheckoutBusinessFingerprint FromPreview(
        Guid userId,
        Guid cartId,
        JsonElement request,
        JsonElement preview)
    {
        return new CheckoutBusinessFingerprint(
            userId,
            ReadGuid(request, "customerId") ?? Guid.Empty,
            ReadGuid(request, "storeId") ?? Guid.Empty,
            ReadGuid(preview, "cartId") ?? cartId,
            ReadString(preview, "cartRowVersion"),
            ReadGuid(request, "vendorId"),
            ReadGuid(request, "vendorBranchId") ?? InferSingleVendorBranchId(preview),
            ReadGuid(request, "paymentMethodId"),
            ReadGuid(request, "deliveryMethodId"),
            ReadCouponCodes(preview),
            ReadGiftSelections(preview),
            ReadInt64(preview, "subtotalMinorUnits"),
            ReadInt64(preview, "discountMinorUnits"),
            ReadInt64(preview, "taxMinorUnits"),
            ReadInt64(preview, "payableMinorUnits"));
    }

    internal static CheckoutBusinessFingerprint FromConfirm(
        Guid userId,
        Guid cartId,
        JsonElement request,
        JsonElement storedPreview)
    {
        // Choice fields come from the confirm request; quoted economics from the stored preview.
        return new CheckoutBusinessFingerprint(
            userId,
            ReadGuid(request, "customerId") ?? Guid.Empty,
            ReadGuid(request, "storeId") ?? Guid.Empty,
            ReadGuid(storedPreview, "cartId") ?? cartId,
            ReadString(request, "cartRowVersion"),
            ReadGuid(request, "vendorId"),
            ReadGuid(request, "vendorBranchId") ?? InferSingleVendorBranchId(storedPreview),
            ReadGuid(request, "paymentMethodId"),
            ReadGuid(request, "deliveryMethodId"),
            ReadCouponCodes(storedPreview),
            ReadGiftSelections(storedPreview),
            ReadInt64(storedPreview, "subtotalMinorUnits"),
            ReadInt64(storedPreview, "discountMinorUnits"),
            ReadInt64(storedPreview, "taxMinorUnits"),
            ReadInt64(storedPreview, "payableMinorUnits"));
    }

    internal static bool IsEligibleForConfirmToken(JsonElement request, JsonElement preview)
    {
        if (ReadBool(request, "methodsOnly"))
        {
            return false;
        }

        if (!ReadBool(preview, "quoteCalculated", defaultValue: true))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(ReadString(preview, "cartRowVersion")))
        {
            return false;
        }

        if (ReadGuid(request, "paymentMethodId") is null
            || ReadGuid(request, "deliveryMethodId") is null)
        {
            return false;
        }

        // A priced confirm token is only for one branch. Multiple groups without an
        // explicit vendorBranchId must not quote or confirm the whole cart.
        if ((ReadGuid(request, "vendorBranchId") ?? InferSingleVendorBranchId(preview)) is null)
        {
            return false;
        }

        return ReadInt64(preview, "payableMinorUnits") >= 0;
    }

    private static Guid? InferSingleVendorBranchId(JsonElement preview)
    {
        if (!TryGetPropertyIgnoreCase(preview, "vendorGroups", out JsonElement groups)
            || groups.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        Guid? only = null;
        foreach (JsonElement group in groups.EnumerateArray())
        {
            Guid? branchId = ReadGuid(group, "vendorBranchId");
            if (branchId is null)
            {
                continue;
            }

            if (only is null)
            {
                only = branchId;
                continue;
            }

            if (only != branchId)
            {
                return null;
            }
        }

        return only;
    }

    private static List<string> ReadCouponCodes(JsonElement preview)
    {
        if (!TryGetPropertyIgnoreCase(preview, "appliedDiscounts", out JsonElement discounts)
            || discounts.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        List<string> codes = [];
        foreach (JsonElement discount in discounts.EnumerateArray())
        {
            string code = ReadString(discount, "code");
            if (code.Length > 0)
            {
                codes.Add(code);
            }
        }

        return codes;
    }

    private static List<CheckoutGiftFingerprint> ReadGiftSelections(JsonElement preview)
    {
        if (!TryGetPropertyIgnoreCase(preview, "volumeGifts", out JsonElement gifts)
            || gifts.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        List<CheckoutGiftFingerprint> selected = [];
        foreach (JsonElement gift in gifts.EnumerateArray())
        {
            Guid? discountId = ReadGuid(gift, "discountId");
            Guid? optionId = ReadGuid(gift, "selectedOptionId") ?? ReadGuid(gift, "selectedId");
            Guid? branchId = ReadGuid(gift, "vendorBranchId");
            if (discountId is null || optionId is null || branchId is null)
            {
                continue;
            }

            selected.Add(new CheckoutGiftFingerprint(discountId.Value, optionId.Value, branchId.Value));
        }

        return selected;
    }

    private static string NormalizeText(string? value) => (value ?? string.Empty).Trim();

    private static Guid? NormalizeGuid(Guid? value) =>
        value is Guid id && id != Guid.Empty ? id : null;

    private static Guid? ReadGuid(JsonElement root, string name)
    {
        if (!TryGetPropertyIgnoreCase(root, name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String
            && Guid.TryParse(value.GetString(), out Guid id)
            && id != Guid.Empty)
        {
            return id;
        }

        return null;
    }

    private static string ReadString(JsonElement root, string name)
    {
        if (!TryGetPropertyIgnoreCase(root, name, out JsonElement value)
            || value.ValueKind != JsonValueKind.String)
        {
            return string.Empty;
        }

        return value.GetString()?.Trim() ?? string.Empty;
    }

    private static long ReadInt64(JsonElement root, string name)
    {
        if (!TryGetPropertyIgnoreCase(root, name, out JsonElement value))
        {
            return 0;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out long number) => number,
            JsonValueKind.String when long.TryParse(
                value.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long parsed) => parsed,
            _ => 0
        };
    }

    private static bool ReadBool(JsonElement root, string name, bool defaultValue = false)
    {
        if (!TryGetPropertyIgnoreCase(root, name, out JsonElement value))
        {
            return defaultValue;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out bool parsed) => parsed,
            _ => defaultValue
        };
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement root, string name, out JsonElement value)
    {
        value = default;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        return false;
    }
}
