namespace OrderPro.BuildingBlocks.Application.Idempotency;

// The current digest is used for new records; the previous digest is only an exact replay candidate.
public sealed record VersionedBusinessFingerprint(string Current, string Previous)
{
    public bool Matches(string persisted) =>
        string.Equals(Current, persisted, StringComparison.Ordinal) || string.Equals(Previous, persisted, StringComparison.Ordinal);

    public bool IsValid => Current is { Length: 47 } && Current.StartsWith("v2:", StringComparison.Ordinal)
        && Convert.TryFromBase64String(Current[3..], new byte[32], out int bytesWritten) && bytesWritten == 32
        && Previous is { Length: 64 } && Previous.All(Uri.IsHexDigit);
}
