using System.Security.Cryptography;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

public sealed class CheckoutPreview : Entity
{
    private CheckoutPreview()
    {
    }
    private CheckoutPreview(
        Guid id,
        Guid cartId,
        Guid userId,
        string cartFingerprint,
        string token,
        string payloadJson,
        DateTime now,
        TimeSpan ttl) : base(id)
    {
        CartId = cartId;
        UserId = userId;
        CartFingerprint = cartFingerprint;
        Token = token;
        PayloadJson = payloadJson;
        ExpiresAtUtc = now.Add(ttl);
        CreatedAtUtc = now;
    }

    public Guid CartId { get; private set; }
    public Guid UserId { get; private set; }
    public string CartFingerprint { get; private set; } = string.Empty;
    public string Token { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? ConsumedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static CheckoutPreview Issue(
        Guid cartId,
        Guid userId,
        string cartFingerprint,
        string payloadJson,
        DateTime now,
        TimeSpan ttl)
    {
        return new CheckoutPreview(
            Guid.NewGuid(),
            cartId,
            userId,
            cartFingerprint,
            Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            payloadJson,
            now,
            ttl);
    }

    public Result ValidateForConfirm(string token, string cartFingerprint, DateTime now)
    {
        if (ConsumedAtUtc is not null
            || now > ExpiresAtUtc
            || !string.Equals(Token, token, StringComparison.Ordinal)
            || !string.Equals(CartFingerprint, cartFingerprint, StringComparison.Ordinal))
        {
            return Result.Failure(AssistantErrors.PreviewInvalid);
        }

        return Result.Success();
    }

    public Result Consume(string token, string cartFingerprint, DateTime now)
    {
        Result valid = ValidateForConfirm(token, cartFingerprint, now);
        if (valid.IsFailure)
        {
            return valid;
        }

        ConsumedAtUtc = now;
        return Result.Success();
    }
}
