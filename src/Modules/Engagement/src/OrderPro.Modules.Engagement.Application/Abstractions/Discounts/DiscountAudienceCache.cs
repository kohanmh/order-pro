using System.Collections.Concurrent;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Process-local audience cache. Restricted-discount ids are global; matched
/// ids are stored per customer. Candidate-subset results are never reused as
/// a full audience. Different customers do not share one wait gate.
/// </summary>
internal static class DiscountAudienceCache
{
    internal const int MaxCustomerEntries = 2048;
    internal const int CustomerStripeCount = 256;
    internal static readonly TimeSpan Ttl = TimeSpan.FromMinutes(2);

    private static readonly ConcurrentDictionary<Guid, AudienceCacheEntry> CustomerMatched = new();
    private static readonly ConcurrentDictionary<Guid, byte> KnownRestricted = new();
    private static readonly ConcurrentDictionary<Guid, byte> KnownUnrestricted = new();
    private static readonly ConcurrentDictionary<(Guid CustomerId, Guid DiscountId), byte> CustomerMatch = new();
    private static readonly SemaphoreSlim[] CustomerStripes = CreateStripes(CustomerStripeCount);
    private static AudienceCacheEntry? restricted;
    private static long version;
    private static DateTime knowledgeExpiresAtUtc = DateTime.MinValue;

    internal static readonly SemaphoreSlim RestrictedGate = new(1, 1);

    internal static long Version => Interlocked.Read(ref version);

    internal static void Invalidate()
    {
        Interlocked.Increment(ref version);
        CustomerMatched.Clear();
        KnownRestricted.Clear();
        KnownUnrestricted.Clear();
        CustomerMatch.Clear();
        knowledgeExpiresAtUtc = DateTime.MinValue;
        Volatile.Write(ref restricted, null);
    }

    internal static bool KnowledgeFresh =>
        knowledgeExpiresAtUtc > DateTime.UtcNow;

    internal static bool TryGetKnownRestriction(Guid discountId, out bool restrictedScheme)
    {
        restrictedScheme = false;
        if (!KnowledgeFresh)
        {
            return false;
        }

        if (KnownRestricted.ContainsKey(discountId))
        {
            restrictedScheme = true;
            return true;
        }

        if (KnownUnrestricted.ContainsKey(discountId))
        {
            restrictedScheme = false;
            return true;
        }

        return false;
    }

    internal static void RememberRestriction(Guid discountId, bool restrictedScheme)
    {
        if (discountId == Guid.Empty)
        {
            return;
        }

        TouchKnowledge();
        if (restrictedScheme)
        {
            KnownRestricted[discountId] = 1;
            KnownUnrestricted.TryRemove(discountId, out _);
        }
        else
        {
            KnownUnrestricted[discountId] = 1;
            KnownRestricted.TryRemove(discountId, out _);
        }
    }

    internal static bool TryGetCustomerMatch(Guid customerId, Guid discountId, out bool matched)
    {
        matched = false;
        if (!KnowledgeFresh)
        {
            return false;
        }

        if (CustomerMatch.TryGetValue((customerId, discountId), out byte value))
        {
            matched = value == 1;
            return true;
        }

        return false;
    }

    internal static void RememberCustomerMatch(Guid customerId, Guid discountId, bool matched)
    {
        if (customerId == Guid.Empty || discountId == Guid.Empty)
        {
            return;
        }

        TouchKnowledge();
        CustomerMatch[(customerId, discountId)] = matched ? (byte)1 : (byte)0;
        EvictCustomerMatchesIfNeeded();
    }

    private static void TouchKnowledge()
    {
        if (KnowledgeFresh)
        {
            return;
        }

        KnownRestricted.Clear();
        KnownUnrestricted.Clear();
        CustomerMatch.Clear();
        knowledgeExpiresAtUtc = DateTime.UtcNow.Add(Ttl);
    }

    private static void EvictCustomerMatchesIfNeeded()
    {
        if (CustomerMatch.Count <= MaxCustomerEntries * 8)
        {
            return;
        }

        foreach ((Guid CustomerId, Guid DiscountId) key in CustomerMatch.Keys.Take(CustomerMatch.Count - (MaxCustomerEntries * 4)))
        {
            CustomerMatch.TryRemove(key, out _);
        }
    }

    internal static bool TryReadRestricted(out HashSet<Guid> discountIds)
    {
        AudienceCacheEntry? entry = Volatile.Read(ref restricted);
        if (entry is not null
            && entry.CacheVersion == Version
            && entry.ExpiresAtUtc > DateTime.UtcNow)
        {
            discountIds = [.. entry.DiscountIds];
            return true;
        }

        discountIds = [];
        return false;
    }

    internal static void StoreRestricted(long loadedVersion, HashSet<Guid> discountIds)
    {
        if (loadedVersion != Version)
        {
            return;
        }

        Volatile.Write(
            ref restricted,
            new AudienceCacheEntry(loadedVersion, DateTime.UtcNow.Add(Ttl), [.. discountIds]));
    }

    internal static bool TryReadCustomer(Guid customerKey, out HashSet<Guid> matched)
    {
        long current = Version;
        if (CustomerMatched.TryGetValue(customerKey, out AudienceCacheEntry? entry)
            && entry.CacheVersion == current
            && entry.ExpiresAtUtc > DateTime.UtcNow)
        {
            matched = [.. entry.DiscountIds];
            return true;
        }

        matched = [];
        return false;
    }

    internal static void StoreCustomer(Guid customerKey, long loadedVersion, HashSet<Guid> matched)
    {
        if (loadedVersion != Version)
        {
            return;
        }

        EvictIfNeeded();
        CustomerMatched[customerKey] = new AudienceCacheEntry(
            loadedVersion,
            DateTime.UtcNow.Add(Ttl),
            [.. matched]);
    }

    internal static SemaphoreSlim CustomerGate(Guid customerKey)
    {
        int stripe = customerKey.GetHashCode() & int.MaxValue;
        return CustomerStripes[stripe % CustomerStripes.Length];
    }

    internal static int CustomerEntryCount => CustomerMatched.Count;

    private static void EvictIfNeeded()
    {
        DateTime now = DateTime.UtcNow;
        foreach (KeyValuePair<Guid, AudienceCacheEntry> pair in CustomerMatched)
        {
            if (pair.Value.ExpiresAtUtc <= now || pair.Value.CacheVersion != Version)
            {
                CustomerMatched.TryRemove(pair.Key, out _);
            }
        }

        if (CustomerMatched.Count < MaxCustomerEntries)
        {
            return;
        }

        foreach (Guid key in CustomerMatched
            .OrderBy(pair => pair.Value.ExpiresAtUtc)
            .Take(Math.Max(1, CustomerMatched.Count - MaxCustomerEntries + 1))
            .Select(pair => pair.Key)
            .ToArray())
        {
            CustomerMatched.TryRemove(key, out _);
        }
    }

    private static SemaphoreSlim[] CreateStripes(int count)
    {
        var stripes = new SemaphoreSlim[count];
        for (int i = 0; i < count; i++)
        {
            stripes[i] = new SemaphoreSlim(1, 1);
        }

        return stripes;
    }

    private sealed record AudienceCacheEntry(
        long CacheVersion,
        DateTime ExpiresAtUtc,
        HashSet<Guid> DiscountIds);
}
