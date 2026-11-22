namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

public sealed record ResolveBulkEffectivePricesQuery(
    IReadOnlyList<ResolveEffectivePriceItem> Items,
    string AccessToken) : IQuery<BulkEffectivePriceResponse>;