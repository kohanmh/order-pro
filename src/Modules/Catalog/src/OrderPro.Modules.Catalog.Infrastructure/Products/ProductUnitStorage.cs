using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Infrastructure.Products;

internal static class ProductUnitStorage
{
    public static ProductUnit Parse(string? value)
    {
        string normalized = (value ?? string.Empty).Trim();
        if (Enum.TryParse(normalized, true, out ProductUnit canonical) && Enum.IsDefined(canonical))
        {
            return canonical;
        }

        return normalized.ToLowerInvariant() switch
        {
            "kg" or "کیلوگرم" or "کيلوگرم" => ProductUnit.Kg,
            "g" or "گرم" => ProductUnit.G,
            "l" or "لیتر" or "ليتر" => ProductUnit.L,
            "ml" or "\u0645\u06CC\u0644\u06CC\u200C\u0644\u06CC\u062A\u0631" or "\u0645\u064A\u0644\u064A\u200C\u0644\u064A\u062A\u0631" => ProductUnit.Ml,
            "box" or "جعبه" => ProductUnit.Box,
            "pack" or "بسته" => ProductUnit.Pack,
            "carton" or "کارتن" => ProductUnit.Carton,
            "piece" or "عدد" => ProductUnit.Piece,
            _ => ProductUnit.Unknown,
        };
    }
}
