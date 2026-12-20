using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class StorePostalCityMatcherTests
{
    [Fact]
    public void City_locality_matches_only_when_type_normalizes_to_shahr()
    {
        Assert.True(StorePostalCityMatcher.IsCityLocality("شهر"));
        Assert.True(StorePostalCityMatcher.IsCityLocality("  شهر "));
        Assert.False(StorePostalCityMatcher.IsCityLocality("روستا"));
        Assert.False(StorePostalCityMatcher.IsCityLocality(null));
    }

    [Fact]
    public void MatchCityId_requires_single_active_province_and_city()
    {
        StorePostalCityMatcher.ProvinceRow[] provinces =
        [
            new StorePostalCityMatcher.ProvinceRow(1, "تهران"),
            new StorePostalCityMatcher.ProvinceRow(2, "البرز"),
        ];
        StorePostalCityMatcher.CityRow[] cities =
        [
            new StorePostalCityMatcher.CityRow(10, 1, "تهران"),
            new StorePostalCityMatcher.CityRow(11, 2, "کرج"),
        ];

        Assert.Equal(10, StorePostalCityMatcher.MatchCityId(provinces, cities, "تهران", "تهران"));
        Assert.Null(StorePostalCityMatcher.MatchCityId(provinces, cities, "تهران", "کرج"));
        Assert.Null(StorePostalCityMatcher.MatchCityId(provinces, cities, "اصفهان", "تهران"));
        Assert.Null(StorePostalCityMatcher.MatchCityId(
            [new StorePostalCityMatcher.ProvinceRow(1, "تهران"), new StorePostalCityMatcher.ProvinceRow(2, "تهران")],
            cities,
            "تهران",
            "تهران"));
    }
}