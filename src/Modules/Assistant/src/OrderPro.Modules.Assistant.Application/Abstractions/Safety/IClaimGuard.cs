namespace OrderPro.Modules.Assistant.Application.Abstractions.Safety;

public sealed record ClaimEvidence(
    bool CartMutated,
    bool OrderPlaced,
    bool HasPriceEvidence,
    bool HasStockEvidence,
    bool HasOfferEvidence);

public interface IClaimGuard
{
    string Sanitize(string userText, string assistantText, ClaimEvidence evidence, string mode = "enforce");
}
