

namespace OrderPro.Modules.Ordering.Application.Abstractions.Proofs;

public static class ProofDownloadPolicy
{
    public static IReadOnlyDictionary<string, string> PrivateHeaders { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Cache-Control"] = "private, no-store, max-age=0",
            ["Pragma"] = "no-cache",
            ["X-Content-Type-Options"] = "nosniff",
            ["X-Robots-Tag"] = "noindex, nofollow",
            ["Cross-Origin-Resource-Policy"] = "same-origin"
        };
}
