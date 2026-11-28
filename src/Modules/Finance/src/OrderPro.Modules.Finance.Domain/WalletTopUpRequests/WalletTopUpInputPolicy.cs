
namespace OrderPro.Modules.Finance.Domain.WalletTopUpRequests;

public static class WalletTopUpInputPolicy
{
    public const int MaxReceiptFileSize = 5 * 1024 * 1024;
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static Result<long> TomanToRial(decimal amountToman)
    {
        if (amountToman <= 0 || decimal.Round(amountToman, 2) != amountToman)
        {
            return Result.Failure<long>(WalletTopUpErrors.InvalidAmount);
        }

        return decimal.ToInt64(amountToman * 10m);
    }

    public static Result<long> LegacyAmountToRial(decimal legacyAmountToman) => TomanToRial(legacyAmountToman);

    public static string? ValidateReceipt(string? fileName, ReadOnlySpan<byte> content)
    {
        if (string.IsNullOrWhiteSpace(fileName) && content.IsEmpty)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(fileName) || content.IsEmpty)
        {
            return "receipt_invalid";
        }

        if (content.Length > MaxReceiptFileSize)
        {
            return "receipt_too_large";
        }

        string extension = Path.GetExtension(fileName).ToLowerInvariant();
        bool valid = extension switch
        {
            ".png" => content.Length >= 8 && content[..8].SequenceEqual(PngSignature),
            ".jpg" or ".jpeg" => content.Length >= 4 && content[0] == 0xff && content[1] == 0xd8 && content[^2] == 0xff && content[^1] == 0xd9,
            ".webp" => content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content.Slice(8, 4).SequenceEqual("WEBP"u8),
            _ => false
        };
        return valid ? null : "receipt_invalid";
    }

    public static Error? ValidateReceiptError(string? fileName, ReadOnlySpan<byte> content) =>
        ValidateReceipt(fileName, content) switch
        {
            null => null,
            "receipt_too_large" => WalletTopUpErrors.ReceiptTooLarge,
            _ => WalletTopUpErrors.ReceiptInvalid
        };

    public static string? DetectExtension(string? fileName, ReadOnlySpan<byte> content)
    {
        if (ValidateReceipt(fileName, content) is not null)
        {
            return null;
        }

        string extension = Path.GetExtension(fileName!).ToLowerInvariant();
        return extension is ".png" or ".jpg" or ".jpeg" or ".webp" ? extension : null;
    }
}
