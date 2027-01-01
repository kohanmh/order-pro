namespace OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;

public sealed record GetModelsRow(
    Guid Id,
    string Name,
    string Version,
    string Status,
    DateTime CreatedAtUtc);
