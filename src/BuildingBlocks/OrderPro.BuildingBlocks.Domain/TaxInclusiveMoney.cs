namespace OrderPro.BuildingBlocks.Domain;

/// <summary>
/// Tax-inclusive list price. Strip tax, apply the discount on the exact net,
/// add tax back, and round only the payable. Display parts are rounded for
/// output and the tax part is the remainder so they add up to <see cref="TaxInclusiveBreakdown.Final"/>.
/// </summary>
public readonly record struct TaxInclusiveBreakdown(
    decimal Gross,
    decimal Net,
    decimal DiscountedNet,
    decimal Tax,
    decimal Final)
{
    public long FinalMinorUnits => ToMinor(Final);

    public long DiscountedNetMinorUnits => ToMinor(DiscountedNet);

    private static long ToMinor(decimal value) =>
        (long)decimal.Round(value, 0, MidpointRounding.AwayFromZero);
}

public static class TaxInclusiveMoney
{
    public static TaxInclusiveBreakdown Compute(decimal gross, decimal taxPercent, decimal discountPercent)
    {
        decimal price = ClampMoney(gross);
        decimal rate = ClampPercent(taxPercent);
        decimal discount = ClampPercent(discountPercent);
        decimal net = Strip(price, rate);
        decimal discounted = net * (100m - discount) / 100m;
        return FromExact(price, rate, net, discounted);
    }

    public static TaxInclusiveBreakdown FromAbsoluteDiscount(
        decimal gross,
        decimal taxPercent,
        decimal discountAmount)
    {
        decimal price = ClampMoney(gross);
        decimal rate = ClampPercent(taxPercent);
        decimal net = Strip(price, rate);
        decimal discount = discountAmount < 0m ? 0m : discountAmount;
        if (discount > net)
        {
            discount = net;
        }

        return FromExact(price, rate, net, net - discount);
    }

    private static TaxInclusiveBreakdown FromExact(
        decimal price,
        decimal rate,
        decimal net,
        decimal discounted)
    {
        if (discounted < 0m)
        {
            discounted = 0m;
        }

        decimal final = Round2(discounted * (100m + rate) / 100m);
        decimal discountedDisplay = Round2(discounted);
        return new TaxInclusiveBreakdown(
            price,
            Round2(net),
            discountedDisplay,
            final - discountedDisplay,
            final);
    }

    private static decimal Strip(decimal gross, decimal rate) =>
        rate <= 0m ? gross : gross * 100m / (100m + rate);

    private static decimal ClampMoney(decimal value) => value < 0m ? 0m : value;

    private static decimal ClampPercent(decimal value)
    {
        if (value < 0m)
        {
            return 0m;
        }

        return value > 100m ? 100m : value;
    }

    private static decimal Round2(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
