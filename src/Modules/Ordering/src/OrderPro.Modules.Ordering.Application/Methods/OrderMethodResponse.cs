

namespace OrderPro.Modules.Ordering.Application.Methods;

public sealed record OrderMethodResponse(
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
    string RowVersion,
    bool Replayed);
