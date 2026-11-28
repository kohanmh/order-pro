
using OrderPro.Modules.Catalog.Domain.Products.ProductImages;
namespace OrderPro.Modules.Catalog.Domain.Products;

public static class CatalogImagePolicy
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public static Result Validate(byte[] content)
    {
        if (content.Length == 0)
        {
            return Result.Failure(ProductImageErrors.FileRequired);
        }

        if (content.Length > MaxBytes)
        {
            return Result.Failure(ProductImageErrors.FileTooLarge);
        }

        return DetectExtension(content) is null
            ? Result.Failure(ProductImageErrors.FileTypeNotAllowed)
            : Result.Success();
    }

    public static string? DetectExtension(byte[] content)
    {
        if (IsJpeg(content))
        {
            return ".jpg";
        }

        if (IsPng(content))
        {
            return ".png";
        }

        if (IsGif(content))
        {
            return ".gif";
        }

        if (IsWebp(content))
        {
            return ".webp";
        }

        return null;
    }

    private static bool IsJpeg(byte[] content) =>
        content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF;

    private static bool IsPng(byte[] content) =>
        content.Length >= 8
        && content[0] == 0x89
        && content[1] == 0x50
        && content[2] == 0x4E
        && content[3] == 0x47
        && content[4] == 0x0D
        && content[5] == 0x0A
        && content[6] == 0x1A
        && content[7] == 0x0A;

    private static bool IsGif(byte[] content) =>
        content.Length >= 6
        && content[0] == (byte)'G'
        && content[1] == (byte)'I'
        && content[2] == (byte)'F'
        && content[3] == (byte)'8'
        && (content[4] == (byte)'7' || content[4] == (byte)'9')
        && content[5] == (byte)'a';

    private static bool IsWebp(byte[] content) =>
        content.Length >= 12
        && content[0] == (byte)'R'
        && content[1] == (byte)'I'
        && content[2] == (byte)'F'
        && content[3] == (byte)'F'
        && content[8] == (byte)'W'
        && content[9] == (byte)'E'
        && content[10] == (byte)'B'
        && content[11] == (byte)'P';
}
