using System.Text.Json.Serialization;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

public sealed record GetAdminDiscountsResponse(
    Guid Id,
    string Name,
    string Code,
    string Category,
    string ValueKind,
    decimal Value,
    string ValueDisplay,
    bool IsActive,
    bool IsExclusive,
    string RowVersion,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? VendorName = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? CustomerCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? IsPublic = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PlanStatus = null);


