namespace OrderPro.BuildingBlocks.Application.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string BaseUrl { get; set; } = string.Empty;

    public string FolderPath { get; set; } = string.Empty;

    public StorageFolderMap[] Folders { get; set; } = [];

    public string? ResolveFolder(string folder)
    {
        string name = (folder ?? string.Empty).Trim();
        if (name.Length == 0 || Folders is not { Length: > 0 })
        {
            return null;
        }

        StorageFolderMap map = Folders[0];
        (string Key, string Value)[] pairs =
        [
            (StorageFolderKeys.Banner, map.Banner),
            (StorageFolderKeys.Brand, map.Brand),
            (StorageFolderKeys.Product, map.Product),
            (StorageFolderKeys.Category, map.Category),
            (StorageFolderKeys.Vendor, map.Vendor),
            (StorageFolderKeys.Discount, map.Discount),
            (StorageFolderKeys.PushCampaign, map.PushCampaign),
            (StorageFolderKeys.Global, map.Global),
            (StorageFolderKeys.Temp, map.Temp)
        ];

        foreach ((string key, string value) in pairs)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            string folderName = value.Trim();
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(folderName, name, StringComparison.OrdinalIgnoreCase))
            {
                return folderName;
            }
        }

        return null;
    }
}

public sealed class StorageFolderMap
{
    public string Banner { get; set; } = string.Empty;
    public string Brand { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string Discount { get; set; } = string.Empty;
    public string PushCampaign { get; set; } = string.Empty;
    public string Global { get; set; } = string.Empty;
    public string Temp { get; set; } = string.Empty;
}

public static class StorageFolderKeys
{
    public const string Banner = "banner";
    public const string Brand = "brand";
    public const string Product = "product";
    public const string Category = "category";
    public const string Vendor = "vendor";
    public const string Discount = "discount";
    public const string PushCampaign = "pushcampaign";
    public const string Global = "global";
    public const string Temp = "temp";
}
