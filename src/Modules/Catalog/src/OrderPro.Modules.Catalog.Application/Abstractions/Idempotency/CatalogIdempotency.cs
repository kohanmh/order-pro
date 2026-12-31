using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static class IdentifierNormalizer
{
    public static Guid[] Normalize(IReadOnlyList<Guid>? ids) =>
        (ids ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToArray();

    public static Guid[] DistinctPreserve(IReadOnlyList<Guid>? ids) =>
        (ids ?? []).Where(x => x != Guid.Empty).Distinct().ToArray();
}

internal static class RowVersionParser
{
    public static Result<byte[]> Parse(string rowVersion, Error invalid)
    {
        if (string.IsNullOrWhiteSpace(rowVersion))
        {
            return Result.Failure<byte[]>(invalid);
        }

        string value = rowVersion.Trim().Trim('"');
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseHex(value[2..], invalid);
        }

        value = value.Replace('-', '+').Replace('_', '/').Replace(' ', '+');
        switch (value.Length % 4)
        {
            case 1:
                return Result.Failure<byte[]>(invalid);
            case 2:
                value += "==";
                break;
            case 3:
                value += "=";
                break;
        }

        try
        {
            byte[] bytes = Convert.FromBase64String(value);
            return bytes.Length == 8
                ? bytes
                : Result.Failure<byte[]>(invalid);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(invalid);
        }
    }

    public static byte[] AlignWithLoaded(byte[] loaded, byte[] client)
    {
        if (loaded.Length == 0)
        {
            return client;
        }

        if (loaded.AsSpan().SequenceEqual(client))
        {
            return loaded;
        }

        if (loaded.Length != client.Length)
        {
            return client;
        }

        byte[] reversed = new byte[client.Length];
        for (int i = 0; i < client.Length; i++)
        {
            reversed[i] = client[client.Length - 1 - i];
        }

        return loaded.AsSpan().SequenceEqual(reversed) ? loaded : client;
    }

    private static Result<byte[]> TryParseHex(string hex, Error invalid)
    {
        if (hex.Length != 16)
        {
            return Result.Failure<byte[]>(invalid);
        }

        try
        {
            return Convert.FromHexString(hex);
        }
        catch (FormatException)
        {
            return Result.Failure<byte[]>(invalid);
        }
    }
}