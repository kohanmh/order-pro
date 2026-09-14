namespace OrderPro.Modules.Catalog.Domain.Products;

public enum ProductUnit
{
    /// <summary>
    /// The persisted source unit has no approved equivalent in OrderPro yet.
    /// It is intentionally not coerced to Piece or Pack.
    /// </summary>
    Unknown = 0,
    Kg = 1,
    G = 2,
    L = 3,
    Ml = 4,
    Box = 5,
    Pack = 6,
    Carton = 7,
    Piece = 8
}
