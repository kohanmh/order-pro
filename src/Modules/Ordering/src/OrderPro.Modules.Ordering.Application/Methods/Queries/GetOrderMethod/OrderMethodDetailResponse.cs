namespace OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethod;

public sealed record OrderMethodDetailResponse(
    Guid Id,
    string Kind,
    string Code,
    string Name,
    string Description,
    int SortOrder,
    bool IsDefault,
    bool IsActive,
    bool UsesCustomerCredit,
    bool UsesWallet,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string RowVersion);
