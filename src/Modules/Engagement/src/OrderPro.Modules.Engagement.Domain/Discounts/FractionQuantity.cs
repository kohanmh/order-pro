using System.Globalization;

namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Exact non-negative rational quantity (e.g. cartons). Stored normalized by gcd so
/// 0.25, 1/4 and their Persian-digit spellings are the same value, while 1/3 stays
/// exact and 0.3333 stays 3333/10000. Comparisons use integer cross-multiplication
/// only — never floating point.
/// </summary>
public readonly record struct FractionQuantity : IComparable<FractionQuantity>
{
    /// <summary>Largest accepted numerator/denominator (safe-range contract).</summary>
    public const long MaxPart = 1_000_000_000;

    private FractionQuantity(long numerator, long denominator)
    {
        Numerator = numerator;
        Denominator = denominator;
    }

    public long Numerator { get; }

    public long Denominator { get; }

    public static FractionQuantity Zero => new(0, 1);

    public bool IsZero => Numerator == 0;

    public static FractionQuantity FromInteger(long value) => new(value, 1);

    internal static FractionQuantity FromNormalized(long numerator, long denominator) =>
        new(numerator, denominator);

    public static bool TryCreate(long numerator, long denominator, out FractionQuantity value)
    {
        value = default;
        if (numerator < 0 || denominator <= 0 || numerator > MaxPart || denominator > MaxPart)
        {
            return false;
        }

        long divisor = Gcd(numerator, denominator);
        value = new FractionQuantity(numerator / divisor, denominator / divisor);
        return true;
    }

    /// <summary>
    /// Accepts "2", "0.25", "1/4" and Persian/Arabic digit spellings ("۰٫۲۵", "۱/۴").
    /// Decimals convert exactly (0.3333 = 3333/10000, never rounded to 1/3).
    /// </summary>
    public static bool TryParse(string? text, out FractionQuantity value)
    {
        value = default;
        string normalized = Normalize(text);
        if (normalized.Length == 0)
        {
            return false;
        }

        int slash = normalized.IndexOf('/');
        if (slash >= 0)
        {
            if (normalized.IndexOf('/', slash + 1) >= 0)
            {
                return false;
            }

            return TryParseInteger(normalized[..slash], out long numerator)
                && TryParseInteger(normalized[(slash + 1)..], out long denominator)
                && denominator > 0
                && TryCreate(numerator, denominator, out value);
        }

        int dot = normalized.IndexOf('.');
        if (dot < 0)
        {
            return TryParseInteger(normalized, out long whole)
                && TryCreate(whole, 1, out value);
        }

        if (normalized.IndexOf('.', dot + 1) >= 0)
        {
            return false;
        }

        string wholePart = normalized[..dot];
        string fractionPart = normalized[(dot + 1)..];
        if (fractionPart.Length is 0 or > 9
            || wholePart.Length > 0 && !TryParseInteger(wholePart, out _))
        {
            return false;
        }

        long wholeValue = wholePart.Length == 0 ? 0 : long.Parse(wholePart, CultureInfo.InvariantCulture);
        if (!TryParseInteger(fractionPart, out long fractionDigits) || wholeValue > MaxPart)
        {
            return false;
        }

        long scale = 1;
        for (int i = 0; i < fractionPart.Length; i++)
        {
            scale *= 10;
        }

        return TryCreate(checked(wholeValue * scale + fractionDigits), scale, out value);
    }

    public int CompareTo(FractionQuantity other) =>
        ((Int128)Numerator * other.Denominator).CompareTo((Int128)other.Numerator * Denominator);

    public static bool operator <(FractionQuantity left, FractionQuantity right) => left.CompareTo(right) < 0;

    public static bool operator <=(FractionQuantity left, FractionQuantity right) => left.CompareTo(right) <= 0;

    public static bool operator >(FractionQuantity left, FractionQuantity right) => left.CompareTo(right) > 0;

    public static bool operator >=(FractionQuantity left, FractionQuantity right) => left.CompareTo(right) >= 0;

    /// <summary>quantity / piecesPerCarton &gt;= this fraction, exactly.</summary>
    public bool IsMetBy(int quantity, int piecesPerCarton) =>
        piecesPerCarton > 0
        && (Int128)quantity * Denominator >= (Int128)Numerator * piecesPerCarton;

    /// <summary>quantity / piecesPerCarton &lt;= this fraction, exactly.</summary>
    public bool IsNotExceededBy(int quantity, int piecesPerCarton) =>
        piecesPerCarton > 0
        && (Int128)quantity * Denominator <= (Int128)Numerator * piecesPerCarton;

    /// <summary>First integer piece quantity reaching this fraction of a carton; null when unreachable.</summary>
    public int? FirstQualifyingQuantity(int piecesPerCarton)
    {
        if (piecesPerCarton <= 0)
        {
            return null;
        }

        Int128 pieces = ((Int128)Numerator * piecesPerCarton + Denominator - 1) / Denominator;
        return pieces > int.MaxValue ? null : (int)pieces;
    }

    /// <summary>Display-only approximation; never used for comparisons.</summary>
    public decimal ToDecimal() => (decimal)Numerator / Denominator;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Numerator}/{Denominator}");

    private static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        Span<char> buffer = stackalloc char[text.Length];
        int length = 0;
        foreach (char c in text.Trim())
        {
            char mapped = c switch
            {
                >= '\u06F0' and <= '\u06F9' => (char)('0' + (c - '\u06F0')),
                >= '\u0660' and <= '\u0669' => (char)('0' + (c - '\u0660')),
                '\u066B' or '\u00B7' => '.',
                _ => c
            };
            if (mapped is ' ' or '\u200C' or '\u066C')
            {
                continue;
            }

            buffer[length++] = mapped;
        }

        return new string(buffer[..length]);
    }

    private static bool TryParseInteger(string text, out long value)
    {
        value = 0;
        if (text.Length == 0)
        {
            return true;
        }

        foreach (char c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value <= MaxPart;
    }

    private static long Gcd(long a, long b)
    {
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        return a == 0 ? 1 : a;
    }
}
