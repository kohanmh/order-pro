using System.Numerics;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

public static class DiscountAmountAllocator
{
    public static Result<long[]> Allocate(long amount, IReadOnlyList<long> weights)
    {
        if (amount < 0)
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        if (weights.Any(x => x < 0))
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        if (weights.Count == 0)
        {
            return Array.Empty<long>();
        }

        IReadOnlyList<long> effective = weights.Sum() > 0 ? weights : weights.Select(_ => 1L).ToArray();
        long total = effective.Sum();
        long[] parts = new long[effective.Count];
        var fractions = new (int Index, BigInteger Remainder)[effective.Count];
        long allocated = 0;
        for (int i = 0; i < effective.Count; i++)
        {
            BigInteger product = (BigInteger)amount * effective[i];
            parts[i] = (long)(product / total);
            fractions[i] = (i, product % total);
            allocated += parts[i];
        }

        foreach ((int Index, BigInteger Remainder) item in fractions
            .OrderByDescending(x => x.Remainder)
            .ThenBy(x => x.Index)
            .Take(checked((int)(amount - allocated))))
        {
            parts[item.Index]++;
        }

        return parts;
    }

    public static Result<long[]> AllocateCapped(
        long amount,
        IReadOnlyList<long> weights,
        IReadOnlyList<long> capacities)
    {
        if (amount < 0
            || weights.Count != capacities.Count
            || weights.Any(x => x < 0)
            || capacities.Any(x => x < 0))
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        long[] allocated = new long[weights.Count];
        long[] remainingCapacities = capacities.ToArray();
        long eligibleCapacity = weights
            .Select((weight, index) => weight > 0 ? capacities[index] : 0)
            .Sum();
        long remaining = Math.Min(amount, eligibleCapacity);
        while (remaining > 0)
        {
            long[] effectiveWeights = weights
                .Select((weight, index) => remainingCapacities[index] > 0 ? weight : 0)
                .ToArray();
            Result<long[]> proposed = Allocate(remaining, effectiveWeights);
            if (proposed.IsFailure)
            {
                return proposed;
            }

            long granted = 0;
            for (int index = 0; index < proposed.Value.Length; index++)
            {
                long part = Math.Min(proposed.Value[index], remainingCapacities[index]);
                allocated[index] = checked(allocated[index] + part);
                remainingCapacities[index] -= part;
                granted = checked(granted + part);
            }

            if (granted <= 0)
            {
                return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
            }

            remaining -= granted;
        }

        return allocated;
    }

    /// <summary>
    /// Allocates <paramref name="amount"/> using per-line intended shares, without moving
    /// unused capacity from one product to another product. Within a product, leftover
    /// may still move between that product's own lines.
    /// </summary>
    public static Result<long[]> AllocatePreservingProductShares(
        long amount,
        IReadOnlyList<DiscountLine> lines,
        IReadOnlyList<long> intendedByLine,
        IReadOnlyList<long> capacities)
    {
        if (amount < 0
            || lines.Count != intendedByLine.Count
            || lines.Count != capacities.Count
            || intendedByLine.Any(x => x < 0)
            || capacities.Any(x => x < 0))
        {
            return Result.Failure<long[]>(DiscountErrors.InvalidUsageAmount);
        }

        if (lines.Count == 0 || amount == 0)
        {
            return new long[lines.Count];
        }

        var productOrder = new List<Guid>();
        var productIndexes = new Dictionary<Guid, List<int>>();
        for (int index = 0; index < lines.Count; index++)
        {
            if (intendedByLine[index] <= 0)
            {
                continue;
            }

            Guid productId = lines[index].ProductId;
            if (!productIndexes.TryGetValue(productId, out List<int>? indexes))
            {
                indexes = [];
                productIndexes[productId] = indexes;
                productOrder.Add(productId);
            }

            indexes.Add(index);
        }

        if (productOrder.Count == 0)
        {
            return new long[lines.Count];
        }

        long[] productIntended = new long[productOrder.Count];
        long[] productCapacity = new long[productOrder.Count];
        for (int productIndex = 0; productIndex < productOrder.Count; productIndex++)
        {
            foreach (int lineIndex in productIndexes[productOrder[productIndex]])
            {
                productIntended[productIndex] = checked(productIntended[productIndex] + intendedByLine[lineIndex]);
                productCapacity[productIndex] = checked(productCapacity[productIndex] + capacities[lineIndex]);
            }
        }

        long[] productGrant = new long[productOrder.Count];
        for (int productIndex = 0; productIndex < productOrder.Count; productIndex++)
        {
            productGrant[productIndex] = Math.Min(productIntended[productIndex], productCapacity[productIndex]);
        }

        long grantTotal = productGrant.Sum();
        long target = Math.Min(amount, grantTotal);
        if (target <= 0)
        {
            return new long[lines.Count];
        }

        if (target < grantTotal)
        {
            Result<long[]> scaled = Allocate(target, productIntended);
            if (scaled.IsFailure)
            {
                return scaled;
            }

            for (int productIndex = 0; productIndex < productOrder.Count; productIndex++)
            {
                productGrant[productIndex] = Math.Min(scaled.Value[productIndex], productCapacity[productIndex]);
            }
        }

        long[] allocated = new long[lines.Count];
        for (int productIndex = 0; productIndex < productOrder.Count; productIndex++)
        {
            long grant = productGrant[productIndex];
            if (grant <= 0)
            {
                continue;
            }

            List<int> indexes = productIndexes[productOrder[productIndex]];
            long[] weights = indexes.Select(index => intendedByLine[index]).ToArray();
            long[] lineCapacities = indexes.Select(index => capacities[index]).ToArray();
            Result<long[]> parts = AllocateCapped(grant, weights, lineCapacities);
            if (parts.IsFailure)
            {
                return parts;
            }

            for (int offset = 0; offset < indexes.Count; offset++)
            {
                allocated[indexes[offset]] = parts.Value[offset];
            }
        }

        return allocated;
    }
}
