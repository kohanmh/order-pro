namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModels;

public sealed record ModelItemResponse(
    Guid Id,
    string Name,
    string Version,
    string Status,
    DateTime CreatedAtUtc);
