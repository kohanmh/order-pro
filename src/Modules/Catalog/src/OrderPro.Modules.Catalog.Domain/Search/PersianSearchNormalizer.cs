namespace OrderPro.Modules.Catalog.Domain.Search;

public static class PersianSearchNormalizer
{
    public static string NormalizeCollapsed(string? value) =>
        OrderPro.BuildingBlocks.Domain.PersianSearchText.NormalizeCollapsed(value);
}
