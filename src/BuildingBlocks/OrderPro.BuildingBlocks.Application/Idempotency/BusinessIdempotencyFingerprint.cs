using System.Security.Cryptography;
using System.Text.Json;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

public static class BusinessIdempotencyFingerprint
{
    public static string Compute(params object?[] values) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values)));
}
