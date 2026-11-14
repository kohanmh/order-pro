namespace OrderPro.Modules.Catalog.Domain.Products;

public static class ProductUnitParser
{
    public static bool TryParse(string? value, out ProductUnit unit)
    {
        string normalized = (value ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            unit = ProductUnit.Unknown;
            return false;
        }

        // Prefer alias / lowercase ETL values (e.g. "piece") before enum name parsing.
        unit = normalized.ToLowerInvariant() switch
        {
            "kg" or "کیلوگرم" or "کيلوگرم" => ProductUnit.Kg,
            "g" or "گرم" => ProductUnit.G,
            "l" or "لیتر" or "ليتر" => ProductUnit.L,
            "ml" or "\u0645\u06CC\u0644\u06CC\u200C\u0644\u06CC\u062A\u0631" or "\u0645\u064A\u0644\u064A\u200C\u0644\u064A\u062A\u0631" => ProductUnit.Ml,
            "box" or "جعبه" => ProductUnit.Box,
            "pack" or "بسته" => ProductUnit.Pack,
            "carton" or "کارتن" => ProductUnit.Carton,
            "piece" or "عدد" => ProductUnit.Piece,
            _ => ProductUnit.Unknown
        };

        if (unit != ProductUnit.Unknown)
        {
            return true;
        }

        if (Enum.TryParse(normalized, ignoreCase: true, out ProductUnit canonical)
            && Enum.IsDefined(canonical)
            && canonical != ProductUnit.Unknown)
        {
            unit = canonical;
            return true;
        }

        unit = ProductUnit.Unknown;
        return false;
    }

    public static string ToCanonicalName(string? value) =>
        TryParse(value, out ProductUnit unit) ? unit.ToString() : (value ?? string.Empty).Trim();
}
