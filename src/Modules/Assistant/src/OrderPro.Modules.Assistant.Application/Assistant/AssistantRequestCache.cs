using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Commerce;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Request-scoped reuse of cart, packaging, offer, and branch-availability reads.
/// Stock quantities stay in memory and are never written to assistant text.
/// </summary>
internal sealed class AssistantRequestCache
{
    private static readonly AsyncLocal<AssistantRequestCache?> Ambient = new();

    private readonly object _gate = new();
    private readonly Dictionary<string, Result<string>> _carts = new(StringComparer.Ordinal);
    private readonly Dictionary<Guid, AssistantProductPackaging> _packaging = new();
    private readonly Dictionary<string, PricingResolvedProductOffer> _offers = new(StringComparer.Ordinal);
    private readonly Dictionary<(Guid BranchId, Guid ProductId), decimal> _stock = new();
    private readonly Dictionary<string, Result<string>> _discountSuggestions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _stages = new(StringComparer.Ordinal);

    public static AssistantRequestCache? Current => Ambient.Value;

    public int CartCalls { get; private set; }
    public int CartHits { get; private set; }
    public int PricingCalls { get; private set; }
    public int PricingHits { get; private set; }
    public int PackagingCalls { get; private set; }
    public int PackagingHits { get; private set; }
    public int AvailabilityCalls { get; private set; }
    public int AvailabilityHits { get; private set; }
    public int CatalogCalls { get; private set; }
    public int CatalogResponseBytes { get; private set; }
    public int ToolCount { get; private set; }
    public int ToolInputChars { get; private set; }
    public int ToolOutputChars { get; private set; }
    public int ModelInputChars { get; private set; }
    public int ModelOutputChars { get; private set; }
    public int LlmRounds { get; private set; }
    public int RawPromptChars { get; private set; }
    public int CompactPromptChars { get; private set; }
    public bool IsVisitorSession { get; private set; }
    public Guid PricingUserId { get; private set; }
    public Guid? VisitorVendorBranchId { get; private set; }
    public CustomerCommerceScope? Commerce { get; private set; }
    public IReadOnlyDictionary<string, long> Stages => _stages;

    public static IDisposable Enter()
    {
        AssistantRequestCache cache = new();
        AssistantRequestCache? previous = Ambient.Value;
        Ambient.Value = cache;
        return new Lease(previous);
    }

    public void NoteTools(int count)
    {
        if (count > 0)
        {
            ToolCount += count;
        }
    }

    public void NoteLlmRound() => LlmRounds++;

    public void NoteToolSizes(int inputChars, int outputChars)
    {
        ToolInputChars += Math.Max(0, inputChars);
        ToolOutputChars += Math.Max(0, outputChars);
    }

    public void NoteModelSizes(int inputChars, int outputChars)
    {
        ModelInputChars += Math.Max(0, inputChars);
        ModelOutputChars += Math.Max(0, outputChars);
    }

    public void NotePrompt(int rawChars, int compactChars)
    {
        RawPromptChars = Math.Max(0, rawChars);
        CompactPromptChars = Math.Max(0, compactChars);
    }

    public bool TryGetCart(Guid userId, Guid customerId, Guid storeId, out Result<string> cart)
    {
        lock (_gate)
        {
            if (_carts.TryGetValue(CartKey(userId, customerId, storeId), out Result<string>? cached)
                && cached is not null)
            {
                cart = cached;
                CartHits++;
                return true;
            }
        }

        cart = default!;
        return false;
    }

    public void RememberCart(Guid userId, Guid customerId, Guid storeId, Result<string> cart)
    {
        lock (_gate)
        {
            _carts[CartKey(userId, customerId, storeId)] = cart;
        }
    }

    public void IncrementCartCalls()
    {
        lock (_gate)
        {
            CartCalls++;
        }
    }

    public bool TryGetPackaging(Guid productId, out AssistantProductPackaging? packaging)
    {
        lock (_gate)
        {
            if (_packaging.TryGetValue(productId, out AssistantProductPackaging? cached))
            {
                PackagingHits++;
                packaging = cached;
                return true;
            }
        }

        packaging = null;
        return false;
    }

    public void RememberPackaging(AssistantProductPackaging packaging)
    {
        lock (_gate)
        {
            _packaging[packaging.ProductId] = packaging;
        }
    }

    public void IncrementPackagingCalls()
    {
        lock (_gate)
        {
            PackagingCalls++;
        }
    }

    public bool TryGetOffer(
        Guid customerId,
        Guid storeId,
        Guid productId,
        int quantity,
        out PricingResolvedProductOffer? offer)
    {
        lock (_gate)
        {
            if (_offers.TryGetValue(OfferKey(customerId, storeId, productId, quantity), out PricingResolvedProductOffer? cached))
            {
                PricingHits++;
                offer = cached;
                return true;
            }
        }

        offer = null;
        return false;
    }

    public void RememberOffer(Guid customerId, Guid storeId, PricingResolvedProductOffer offer)
    {
        lock (_gate)
        {
            _offers[OfferKey(customerId, storeId, offer.ProductId, offer.RequestedQuantity)] = offer;
        }
    }

    public void IncrementPricingCalls()
    {
        lock (_gate)
        {
            PricingCalls++;
        }
    }

    public bool TryGetStock(Guid branchId, Guid productId, out decimal available)
    {
        lock (_gate)
        {
            if (_stock.TryGetValue((branchId, productId), out available))
            {
                AvailabilityHits++;
                return true;
            }
        }

        available = 0m;
        return false;
    }

    public void RememberStock(Guid branchId, Guid productId, decimal available)
    {
        lock (_gate)
        {
            _stock[(branchId, productId)] = available;
        }
    }

    public void IncrementAvailabilityCalls()
    {
        lock (_gate)
        {
            AvailabilityCalls++;
        }
    }

    public void BindCommerce(bool isVisitorSession, Guid pricingUserId, Guid? visitorVendorBranchId)
    {
        IsVisitorSession = isVisitorSession;
        PricingUserId = pricingUserId;
        VisitorVendorBranchId = visitorVendorBranchId;
    }

    public void BindCommerceScope(CustomerCommerceScope scope)
    {
        Commerce = scope;
        BindCommerce(scope.IsVisitorSession, scope.PricingUserId, scope.VisitorVendorBranchId);
    }

    public void NoteStage(string name, long elapsedMilliseconds)
    {
        if (string.IsNullOrWhiteSpace(name) || elapsedMilliseconds < 0)
        {
            return;
        }

        lock (_gate)
        {
            _stages[name] = _stages.GetValueOrDefault(name) + elapsedMilliseconds;
        }
    }

    public bool TryGetDiscountSuggestions(string key, out Result<string> suggestions)
    {
        lock (_gate)
        {
            if (_discountSuggestions.TryGetValue(key, out Result<string>? cached) && cached is not null)
            {
                suggestions = cached;
                return true;
            }
        }

        suggestions = default!;
        return false;
    }

    public void RememberDiscountSuggestions(string key, Result<string> suggestions)
    {
        lock (_gate)
        {
            _discountSuggestions[key] = suggestions;
        }
    }

    public void NoteCatalogRead(int responseBytes)
    {
        lock (_gate)
        {
            CatalogCalls++;
            if (responseBytes > 0)
            {
                CatalogResponseBytes += responseBytes;
            }
        }
    }

    /// <summary>
    /// Cart mutation changes on-hand remaining. Drop cart and stock snapshots; offers stay.
    /// </summary>
    public void InvalidateMutableReads()
    {
        lock (_gate)
        {
            _carts.Clear();
            _stock.Clear();
            _discountSuggestions.Clear();
        }
    }

    private static string CartKey(Guid userId, Guid customerId, Guid storeId) =>
        $"{userId:N}:{customerId:N}:{storeId:N}";

    private static string OfferKey(Guid customerId, Guid storeId, Guid productId, int quantity) =>
        $"{customerId:N}:{storeId:N}:{productId:N}:{quantity}";

    private sealed class Lease(AssistantRequestCache? previous) : IDisposable
    {
        public void Dispose() => Ambient.Value = previous;
    }
}
