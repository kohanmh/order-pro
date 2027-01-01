namespace OrderPro.BuildingBlocks.Domain;

/// <summary>Catalog and Pricing storefront display. Two decimal places, AwayFromZero.</summary>
public sealed record CommercialDisplayPrices(
    decimal Price,
    decimal BasePrice,
    decimal DiscountPrice,
    decimal FinalPrice);

/// <summary>Checkout, invoice, and order payable line. Whole IRR minor units.</summary>
public sealed record CommercialSettlementLine(
    long UnitNetMinorUnits,
    long SubtotalMinorUnits,
    long DiscountMinorUnits,
    long TaxMinorUnits,
    long PayableMinorUnits);

/// <summary>
/// Shared money math. Display keeps two decimals. Settlement payable amounts are whole rials.
/// Callers must not feed display amounts into checkout, invoice, or order totals.
/// </summary>
public static class CommercialMoney
{
    public const string SettlementCurrency = "IRR";

    public const MidpointRounding Rounding = MidpointRounding.AwayFromZero;

    public static bool IsSettlementCurrency(string? currency) =>
        string.Equals(currency, SettlementCurrency, StringComparison.Ordinal);

    /// <summary>Tax-inclusive gross to exclusive net at 2 decimal places.</summary>
    public static decimal DisplayNetFromGross(decimal grossAmount, decimal taxPercent)
    {
        if (grossAmount <= 0 || taxPercent <= 0)
        {
            return grossAmount < 0 ? 0m : grossAmount;
        }

        return decimal.Round(grossAmount * 100m / (100m + taxPercent), 2, Rounding);
    }

    /// <summary>Tax on an exclusive display amount at 2 decimal places.</summary>
    public static decimal DisplayTax(decimal taxableAmount, decimal taxPercent)
    {
        if (taxableAmount <= 0 || taxPercent <= 0)
        {
            return 0m;
        }

        return decimal.Round(taxableAmount * taxPercent / 100m, 2, Rounding);
    }

    /// <summary>
    /// Storefront unit display. A zero discount keeps the listed tax-inclusive price.
    /// </summary>
    public static CommercialDisplayPrices DisplayUnit(
        decimal listedPrice,
        decimal taxPercent,
        decimal discountPercent)
    {
        decimal tax = taxPercent > 0 ? taxPercent : 0m;
        decimal discount = discountPercent < 0 ? 0m : Math.Min(100m, discountPercent);
        decimal price = listedPrice < 0 ? 0m : listedPrice;
        decimal basePrice = DisplayNetFromGross(price, tax);
        if (discount == 0m)
        {
            return new CommercialDisplayPrices(price, basePrice, basePrice, price);
        }

        decimal discountPrice = decimal.Round(
            basePrice - discount * basePrice / 100m,
            2,
            Rounding);
        if (discountPrice < 0m)
        {
            discountPrice = 0m;
        }

        decimal finalPrice = discountPrice + DisplayTax(discountPrice, tax);
        return new CommercialDisplayPrices(price, basePrice, discountPrice, finalPrice);
    }

    /// <summary>Strip tax to a whole rial. Same rule as checkout unit net.</summary>
    public static long SettlementNet(long grossMinorUnits, decimal taxPercent)
    {
        if (grossMinorUnits <= 0 || taxPercent <= 0)
        {
            return grossMinorUnits;
        }

        return (long)decimal.Round(
            grossMinorUnits * 100m / (100m + taxPercent),
            0,
            Rounding);
    }

    /// <summary>Reapply tax to a whole-rial net. Suggestion display only; not a second payable round.</summary>
    public static long SettlementGross(long netMinorUnits, decimal taxPercent)
    {
        if (netMinorUnits <= 0 || taxPercent <= 0)
        {
            return netMinorUnits;
        }

        return (long)decimal.Round(
            netMinorUnits * (100m + taxPercent) / 100m,
            0,
            Rounding);
    }

    /// <summary>
    /// Tax after an exclusive discount, whole rials. Invalid inputs return false.
    /// A non-positive subtotal or a zero rate returns tax 0, matching checkout.
    /// </summary>
    public static bool TryTaxAfterDiscount(
        long subtotalMinorUnits,
        long discountMinorUnits,
        decimal taxPercent,
        out long taxMinorUnits)
    {
        taxMinorUnits = 0;
        if (discountMinorUnits < 0 || taxPercent is < 0 or > 100)
        {
            return false;
        }

        if (subtotalMinorUnits <= 0 || taxPercent == 0)
        {
            return true;
        }

        if (discountMinorUnits > subtotalMinorUnits)
        {
            return false;
        }

        try
        {
            taxMinorUnits = checked((long)decimal.Round(
                (subtotalMinorUnits - discountMinorUnits) * taxPercent / 100m,
                0,
                Rounding));
            return true;
        }
        catch (OverflowException)
        {
            taxMinorUnits = 0;
            return false;
        }
    }

    /// <summary>Percent of a whole-rial base, rounded once to a whole rial.</summary>
    public static bool TryPercentDiscount(long baseMinorUnits, decimal percent, out long discountMinorUnits)
    {
        discountMinorUnits = 0;
        if (baseMinorUnits < 0 || percent < 0)
        {
            return false;
        }

        if (baseMinorUnits == 0 || percent == 0)
        {
            return true;
        }

        decimal capped = Math.Min(100m, percent);
        try
        {
            discountMinorUnits = checked((long)decimal.Round(baseMinorUnits * capped / 100m, 0, Rounding));
            return true;
        }
        catch (OverflowException)
        {
            discountMinorUnits = 0;
            return false;
        }
    }

    /// <summary>Fixed discount cannot exceed the payable base.</summary>
    public static bool TryCapFixed(long amountMinorUnits, long capMinorUnits, out long cappedMinorUnits)
    {
        cappedMinorUnits = 0;
        if (amountMinorUnits < 0 || capMinorUnits < 0)
        {
            return false;
        }

        cappedMinorUnits = Math.Min(amountMinorUnits, capMinorUnits);
        return true;
    }

    /// <summary>
    /// Split <paramref name="amountMinorUnits"/> by rial weights.
    /// Remainder goes to the largest fractional part, then the lowest index.
    /// A zero weight total is rejected instead of dividing by zero.
    /// </summary>
    public static bool TryAllocateByWeight(
        long amountMinorUnits,
        IReadOnlyList<long> weights,
        out long[] parts)
    {
        parts = [];
        if (amountMinorUnits < 0 || weights is null || weights.Any(weight => weight < 0))
        {
            return false;
        }

        if (weights.Count == 0)
        {
            return amountMinorUnits == 0;
        }

        try
        {
            long total = 0;
            foreach (long weight in weights)
            {
                total = checked(total + weight);
            }

            if (total == 0)
            {
                return amountMinorUnits == 0;
            }

            parts = new long[weights.Count];
            var fractions = new (int Index, long Remainder)[weights.Count];
            long allocated = 0;
            for (int index = 0; index < weights.Count; index++)
            {
                long product = checked(amountMinorUnits * weights[index]);
                parts[index] = product / total;
                fractions[index] = (index, product % total);
                allocated = checked(allocated + parts[index]);
            }

            int leftover = checked((int)(amountMinorUnits - allocated));
            foreach ((int Index, long Remainder) item in fractions
                .OrderByDescending(entry => entry.Remainder)
                .ThenBy(entry => entry.Index)
                .Take(leftover))
            {
                parts[item.Index] = checked(parts[item.Index] + 1);
            }

            return true;
        }
        catch (OverflowException)
        {
            parts = [];
            return false;
        }
    }

    public static long SavingsAmount(long amountBeforeMinorUnits, long payableMinorUnits) =>
        Math.Max(0, amountBeforeMinorUnits - payableMinorUnits);

    /// <summary>Savings percent for settlement reports. Whole percent, AwayFromZero.</summary>
    public static bool TrySavingsPercent(long savingsMinorUnits, long grossMinorUnits, out int percent)
    {
        percent = 0;
        if (grossMinorUnits < 0 || savingsMinorUnits < 0)
        {
            return false;
        }

        if (grossMinorUnits == 0)
        {
            return true;
        }

        try
        {
            percent = checked((int)decimal.Round(
                100m * savingsMinorUnits / grossMinorUnits,
                0,
                Rounding));
            return true;
        }
        catch (OverflowException)
        {
            percent = 0;
            return false;
        }
    }

    /// <summary>
    /// Payable line: whole-rial unit net, times quantity, minus exclusive discount, plus tax once.
    /// </summary>
    public static bool TrySettlementLine(
        long unitGrossMinorUnits,
        int quantity,
        decimal taxPercent,
        long lineDiscountMinorUnits,
        string? currency,
        out CommercialSettlementLine line)
    {
        line = new CommercialSettlementLine(0, 0, 0, 0, 0);
        if (!IsSettlementCurrency(currency)
            || unitGrossMinorUnits < 0
            || quantity <= 0
            || lineDiscountMinorUnits < 0)
        {
            return false;
        }

        try
        {
            long unitNet = SettlementNet(unitGrossMinorUnits, taxPercent);
            long subtotal = checked(unitNet * quantity);
            if (!TryCapFixed(lineDiscountMinorUnits, subtotal, out long discount))
            {
                return false;
            }

            if (!TryTaxAfterDiscount(subtotal, discount, taxPercent, out long tax))
            {
                return false;
            }

            long payable = checked(subtotal - discount + tax);
            line = new CommercialSettlementLine(unitNet, subtotal, discount, tax, payable);
            return true;
        }
        catch (OverflowException)
        {
            line = new CommercialSettlementLine(0, 0, 0, 0, 0);
            return false;
        }
    }

    /// <summary>Whole listed rial. Fractional sell prices are not settlement inputs.</summary>
    public static bool TryWholeMinorUnits(decimal amount, out long minorUnits)
    {
        minorUnits = 0;
        if (amount < 0 || amount > long.MaxValue || decimal.Truncate(amount) != amount)
        {
            return false;
        }

        minorUnits = decimal.ToInt64(amount);
        return true;
    }
}
