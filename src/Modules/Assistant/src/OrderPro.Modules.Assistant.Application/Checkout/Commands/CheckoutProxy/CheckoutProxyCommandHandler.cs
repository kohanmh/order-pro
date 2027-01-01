using System.Text;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Checkout;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;

internal sealed class CheckoutProxyCommandHandler(
    IOrderingCartApi ordering,
    ICheckoutPreviewCommandRepository checkoutPreviewRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CheckoutProxyCommand, string>
{
    public async Task<Result<string>> Handle(CheckoutProxyCommand request, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(request.BodyJson) ? "{}" : request.BodyJson);
        JsonElement requestBody = document.RootElement;
        DateTime now = clock.UtcNow;

        if (!request.Confirm)
        {
            Result<string> preview = await AssistantOrderingQueries.PreviewCheckoutAsync(
                ordering,
                request.CartId,
                request.UserId,
                request.Bearer,
                request.BodyJson,
                cancellationToken);
            if (preview.IsFailure)
            {
                return preview;
            }

            string sanitizedPreview = CheckoutPreviewSanitizer.StripStockQuantities(preview.Value);
            using var previewDocument = JsonDocument.Parse(sanitizedPreview);
            JsonElement previewBody = previewDocument.RootElement;

            if (!CheckoutBusinessFingerprintHasher.IsEligibleForConfirmToken(requestBody, previewBody))
            {
                // methodsOnly / incomplete quote: return Ordering preview without a confirm token.
                return JsonSerializer.Serialize(new
                {
                    previewToken = (string?)null,
                    expiresAtUtc = (DateTime?)null,
                    preview = JsonSerializer.Deserialize<JsonElement>(sanitizedPreview)
                });
            }

            string previewFingerprint = CheckoutBusinessFingerprintHasher.Compute(
                CheckoutBusinessFingerprintHasher.FromPreview(
                    request.UserId,
                    request.CartId,
                    requestBody,
                    previewBody));

            var issued = CheckoutPreview.Issue(
                request.CartId,
                request.UserId,
                previewFingerprint,
                sanitizedPreview,
                now,
                TimeSpan.FromMinutes(10));
            checkoutPreviewRepository.Add(issued);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return JsonSerializer.Serialize(new
            {
                previewToken = issued.Token,
                expiresAtUtc = issued.ExpiresAtUtc,
                preview = JsonSerializer.Deserialize<JsonElement>(sanitizedPreview)
            });
        }

        if (!HasGuidProperty(requestBody, "paymentMethodId"))
        {
            return Result.Failure<string>(AssistantErrors.PaymentMethodRequired);
        }

        if (!HasGuidProperty(requestBody, "deliveryMethodId"))
        {
            return Result.Failure<string>(AssistantErrors.DeliveryMethodRequired);
        }

        if (!HasGuidProperty(requestBody, "vendorBranchId"))
        {
            return Result.Failure<string>(AssistantErrors.VendorBranchRequired);
        }

        string token = ReadString(requestBody, "previewToken");
        CheckoutPreview? stored = await checkoutPreviewRepository.GetCheckoutPreviewByTokenAsync(token, cancellationToken);
        if (stored is null || stored.CartId != request.CartId || stored.UserId != request.UserId)
        {
            return Result.Failure<string>(AssistantErrors.PreviewInvalid);
        }

        using var storedPreviewDocument = JsonDocument.Parse(
            string.IsNullOrWhiteSpace(stored.PayloadJson) ? "{}" : stored.PayloadJson);
        string cartFingerprint = CheckoutBusinessFingerprintHasher.Compute(
            CheckoutBusinessFingerprintHasher.FromConfirm(
                request.UserId,
                request.CartId,
                requestBody,
                storedPreviewDocument.RootElement));

        string confirmBody = EnsureIdempotencyKey(request.BodyJson, token);

        // Lost HTTP response after Ordering success: token is already consumed.
        // Replay only through Ordering idempotency — never mint a second order.
        if (stored.AllowsOrderingReplay(token, cartFingerprint))
        {
            return await AssistantOrderingQueries.ConfirmCheckoutAsync(
                ordering,
                request.CartId,
                request.UserId,
                request.Bearer,
                confirmBody,
                cancellationToken);
        }

        Result valid = stored.ValidateForConfirm(token, cartFingerprint, now);
        if (valid.IsFailure)
        {
            return Result.Failure<string>(valid.Error);
        }

        Result<string> confirmed = await AssistantOrderingQueries.ConfirmCheckoutAsync(
            ordering,
            request.CartId,
            request.UserId,
            request.Bearer,
            confirmBody,
            cancellationToken);
        if (confirmed.IsFailure)
        {
            return confirmed;
        }

        Result consume = stored.Consume(token, cartFingerprint, now);
        if (consume.IsFailure)
        {
            // Ordering succeeded; treat as success even if a concurrent consumer raced the token.
            return confirmed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return confirmed;
    }

    private static string EnsureIdempotencyKey(string bodyJson, string previewToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(bodyJson) ? "{}" : bodyJson);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return bodyJson;
        }

        if (HasIdempotencyKey(document.RootElement))
        {
            return bodyJson;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(property.Name, "idempotencyKey", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                writer.WritePropertyName(property.Name);
                property.Value.WriteTo(writer);
            }

            writer.WriteString("idempotencyKey", $"assistant-checkout-{previewToken}");
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static bool HasIdempotencyKey(JsonElement root)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, "idempotencyKey", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(property.Value.GetString());
        }

        return false;
    }

    private static string ReadString(JsonElement root, string name)
    {
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String)
            {
                return property.Value.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static bool HasGuidProperty(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.String
                && Guid.TryParse(property.Value.GetString(), out Guid id)
                && id != Guid.Empty;
        }

        return false;
    }
}
