namespace OrderPro.BuildingBlocks.Application.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string BaseUrl { get; set; } = string.Empty;

    public string FolderPath { get; set; } = string.Empty;

    public string[] Folders { get; set; } = [];
}
