namespace OrderPro.Modules.Identity.Infrastructure.Identity.Finnotech;

internal sealed class FinnotechOptions
{
    public const string SectionName = "Finnotech";

    public string BaseUrl { get; set; } = "https://api.finnotech.ir/";

    public string TokenPath { get; set; } = "dev/v2/oauth2/token";

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string Nid { get; set; } = string.Empty;

    /// <summary>
    /// Comma-separated scopes requested for the Client Credential token.
    /// </summary>
    public string Scopes { get; set; } =
        "facility:shahkar:get,kyc:identification-inquiry:get,ecity:postal-code-inquiry-coordinates:get";

    public int TimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// Refresh the access token this many seconds before <c>lifeTime</c> elapses.
    /// </summary>
    public int RefreshSkewSeconds { get; set; } = 60;
}
