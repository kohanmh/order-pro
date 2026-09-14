using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Domain.Campaigns;

public static class PushMediaPolicy
{
    public const int MaximumImageBytes = 8 * 1024 * 1024;
    public const int MaximumAnimationBytes = 15 * 1024 * 1024;
    public const int MaximumVideoBytes = 50 * 1024 * 1024;
    public const string PublicAssetWarning = "رسانه پوش یک دارایی عمومی است؛ فایل محرمانه یا شخصی بارگذاری نکنید.";

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
    private static readonly byte[] WebmSignature = [0x1a, 0x45, 0xdf, 0xa3];

    public static Result Validate(
        PushMediaKind kind,
        string fileName,
        ReadOnlySpan<byte> content,
        string? posterName = null,
        ReadOnlySpan<byte> poster = default)
    {
        if (kind == PushMediaKind.None)
        {
            return content.IsEmpty && poster.IsEmpty
                ? Result.Success()
                : Result.Failure(CampaignErrors.MediaTypeRequired);
        }

        if (content.IsEmpty)
        {
            return Result.Failure(CampaignErrors.MediaFileRequired);
        }

        string extension = Extension(fileName);
        Result media = kind switch
        {
            PushMediaKind.Image => ValidateImage(extension, content),
            PushMediaKind.Animation => ValidateAnimation(extension, content),
            PushMediaKind.Video => ValidateVideo(extension, content),
            _ => Result.Failure(CampaignErrors.MediaTypeRequired)
        };

        if (media.IsFailure)
        {
            return media;
        }

        if (poster.IsEmpty)
        {
            return Result.Success();
        }

        string posterExtension = Extension(posterName ?? string.Empty);
        if (kind != PushMediaKind.Video
            || poster.Length > MaximumImageBytes
            || posterExtension is not ("jpg" or "jpeg" or "png" or "webp")
            || !ImageMatches(posterExtension, poster))
        {
            return Result.Failure(CampaignErrors.InvalidPoster);
        }

        return Result.Success();
    }

    private static Result ValidateImage(string extension, ReadOnlySpan<byte> content)
    {
        if (content.Length > MaximumImageBytes
            || extension is not ("jpg" or "jpeg" or "png" or "webp")
            || !ImageMatches(extension, content))
        {
            return Result.Failure(CampaignErrors.InvalidImage);
        }

        return Result.Success();
    }

    private static Result ValidateAnimation(string extension, ReadOnlySpan<byte> content)
    {
        if (content.Length > MaximumAnimationBytes
            || extension is not ("gif" or "webp")
            || !ImageMatches(extension, content)
            || !IsAnimated(extension, content))
        {
            return Result.Failure(CampaignErrors.InvalidAnimation);
        }

        return Result.Success();
    }

    private static Result ValidateVideo(string extension, ReadOnlySpan<byte> content)
    {
        if (content.Length > MaximumVideoBytes
            || extension is not ("mp4" or "webm")
            || !VideoMatches(extension, content))
        {
            return Result.Failure(CampaignErrors.InvalidVideo);
        }

        return Result.Success();
    }

    private static string Extension(string value) =>
        Path.GetExtension(value ?? string.Empty).TrimStart('.').ToLowerInvariant();

    private static bool ImageMatches(string extension, ReadOnlySpan<byte> bytes) => extension switch
    {
        "jpg" or "jpeg" => bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff,
        "png" => bytes.Length >= 8 && bytes[..8].SequenceEqual(PngSignature),
        "gif" => bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8),
        "webp" => bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8),
        _ => false
    };

    private static bool VideoMatches(string extension, ReadOnlySpan<byte> bytes) => extension switch
    {
        "mp4" => bytes.Length >= 12 && bytes[4..8].SequenceEqual("ftyp"u8),
        "webm" => bytes.Length >= 4 && bytes[..4].SequenceEqual(WebmSignature),
        _ => false
    };

    private static bool IsAnimated(string extension, ReadOnlySpan<byte> bytes) =>
        extension == "gif" ? Count(bytes, 0x2c) > 1 : IndexOf(bytes, "ANIM"u8) >= 0 || CountSequence(bytes, "ANMF"u8) > 1;

    private static int Count(ReadOnlySpan<byte> bytes, byte value)
    {
        int count = 0;
        foreach (byte item in bytes)
        {
            if (item == value)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountSequence(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> value)
    {
        int count = 0;
        for (int i = 0; i <= bytes.Length - value.Length; i++)
        {
            if (bytes.Slice(i, value.Length).SequenceEqual(value))
            {
                count++;
            }
        }

        return count;
    }

    private static int IndexOf(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> value)
    {
        for (int i = 0; i <= bytes.Length - value.Length; i++)
        {
            if (bytes.Slice(i, value.Length).SequenceEqual(value))
            {
                return i;
            }
        }

        return -1;
    }
}
