using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;

internal sealed class CheckoutProxyCommandHandler(
    IOrderingCartApi ordering,
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<CheckoutProxyCommand, string>
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    public async Task<Result<string>> Handle(CheckoutProxyCommand request, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(request.BodyJson) ? "{}" : request.BodyJson);
        string cartFingerprint = ComputeFingerprint(document.RootElement);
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

            var issued = CheckoutPreview.Issue(
                request.CartId,
                request.UserId,
                cartFingerprint,
                preview.Value,
                now,
                TimeSpan.FromMinutes(10));
            store.AddCheckoutPreview(issued);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return JsonSerializer.Serialize(new
            {
                previewToken = issued.Token,
                expiresAtUtc = issued.ExpiresAtUtc,
                preview = JsonSerializer.Deserialize<JsonElement>(preview.Value)
            });
        }

        if (!HasGuidProperty(document.RootElement, "paymentMethodId"))
        {
            return Result.Failure<string>(AssistantErrors.PaymentMethodRequired);
        }

        if (!HasGuidProperty(document.RootElement, "deliveryMethodId"))
        {
            return Result.Failure<string>(AssistantErrors.DeliveryMethodRequired);
        }

        string token = ReadString(document.RootElement, "previewToken");
        CheckoutPreview? stored = await store.GetCheckoutPreviewByTokenAsync(token, cancellationToken);
        if (stored is null || stored.CartId != request.CartId || stored.UserId != request.UserId)
        {
            return Result.Failure<string>(AssistantErrors.PreviewInvalid);
        }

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

    private static string ComputeFingerprint(JsonElement body)
    {
        // Payment/delivery must match between preview and confirm. Token and idempotency are excluded.
        string canonical = JsonSerializer.Serialize(
            body.ValueKind == JsonValueKind.Object
                ? body.EnumerateObject()
                    .Where(property =>
                        !string.Equals(property.Name, "previewToken", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(property.Name, "idempotencyKey", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(property => property.Name, StringComparer.Ordinal)
                    .ToDictionary(property => property.Name, property => property.Value)
                : new Dictionary<string, JsonElement>(),
            WebJson);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash).ToLowerInvariant();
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
