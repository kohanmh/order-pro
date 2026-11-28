using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;

internal sealed class CheckoutProxyCommandHandler(
    IOrderCheckout checkout,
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
            Result<string> preview = await checkout.PreviewAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken);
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

        string token = document.RootElement.TryGetProperty("previewToken", out JsonElement tokenNode)
            ? tokenNode.GetString() ?? string.Empty
            : string.Empty;
        CheckoutPreview? stored = await store.GetCheckoutPreviewByTokenAsync(token, cancellationToken);
        if (stored is null || stored.CartId != request.CartId || stored.UserId != request.UserId)
        {
            return Result.Failure<string>(AssistantErrors.PreviewInvalid);
        }

        Result consume = stored.Consume(token, cartFingerprint, now);
        if (consume.IsFailure)
        {
            return Result.Failure<string>(consume.Error);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await checkout.ConfirmAsync(request.CartId, request.Bearer, request.BodyJson, cancellationToken);
    }

    private static string ComputeFingerprint(JsonElement body)
    {
        string canonical = JsonSerializer.Serialize(
            body.ValueKind == JsonValueKind.Object
                ? body.EnumerateObject()
                    .Where(property => !string.Equals(property.Name, "previewToken", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(property => property.Name, StringComparer.Ordinal)
                    .ToDictionary(property => property.Name, property => property.Value)
                : new Dictionary<string, JsonElement>(),
            WebJson);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
