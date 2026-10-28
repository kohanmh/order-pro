using OrderPro.Modules.Catalog.Domain.Products;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class ProductUnitDisplay
{
    public static string ToFa(string unit)
    {
        if (!Enum.TryParse(unit, true, out ProductUnit parsed) || !Enum.IsDefined(parsed))
        {
            return unit;
        }

        return parsed switch
        {
            ProductUnit.Kg => "کیلوگرم",
            ProductUnit.G => "گرم",
            ProductUnit.L => "لیتر",
            ProductUnit.Ml => "\u0645\u06CC\u0644\u06CC\u200C\u0644\u06CC\u062A\u0631",
            ProductUnit.Box => "جعبه",
            ProductUnit.Pack => "بسته",
            ProductUnit.Carton => "کارتن",
            ProductUnit.Piece => "عدد",
            _ => unit
        };
    }
}
