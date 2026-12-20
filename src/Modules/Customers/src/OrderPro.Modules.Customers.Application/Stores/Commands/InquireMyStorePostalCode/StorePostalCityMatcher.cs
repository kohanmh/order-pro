using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

internal static class StorePostalCityMatcher
{
    public sealed record ProvinceRow(int Id, string Name);

    public sealed record CityRow(int Id, int ProvinceId, string Name);

    public static bool IsCityLocality(string? localityType) =>
        PersianSearchText.NormalizeCollapsed(localityType) == PersianSearchText.NormalizeCollapsed("شهر");

    public static int? MatchCityId(
        IReadOnlyList<ProvinceRow> provinces,
        IReadOnlyList<CityRow> cities,
        string? provinceName,
        string? cityName)
    {
        string normalizedProvince = PersianSearchText.NormalizeCollapsed(provinceName);
        string normalizedCity = PersianSearchText.NormalizeCollapsed(cityName);
        if (normalizedProvince.Length == 0 || normalizedCity.Length == 0)
        {
            return null;
        }

        int[] matchedProvinces = [.. provinces
            .Where(row => row.Name.Length > 0
                && PersianSearchText.NormalizeCollapsed(row.Name) == normalizedProvince)
            .Select(row => row.Id)];

        if (matchedProvinces.Length != 1)
        {
            return null;
        }

        int provinceId = matchedProvinces[0];
        int[] matchedCities = [.. cities
            .Where(row => row.ProvinceId == provinceId
                && PersianSearchText.NormalizeCollapsed(row.Name) == normalizedCity)
            .Select(row => row.Id)];

        return matchedCities.Length == 1 ? matchedCities[0] : null;
    }
}
