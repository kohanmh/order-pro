

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

internal static class OrderUnitDisplay
{
    public static string ToFa(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return string.Empty;
        }

        return unit.Trim() switch
        {
            "Kg" or "kg" => "کیلوگرم",
            "G" or "g" => "گرم",
            "L" or "l" => "لیتر",
            "Ml" or "ml" => "میلی لیتر",
            "Box" or "box" => "جعبه",
            "Pack" or "pack" => "بسته",
            "Carton" or "carton" => "کارتن",
            "Piece" or "piece" => "عدد",
            "Unknown" or "unknown" => unit,
            _ => unit
        };
    }
}
