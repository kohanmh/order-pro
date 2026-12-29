namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Distinguishes an unrestricted load from a resolved store scope, an empty
/// but valid scope, an invalid request, and a failed lookup. An empty vendor
/// or branch set must never be treated as "all vendors".
/// </summary>
internal enum DiscountScopeState
{
    Unrestricted = 0,
    Resolved = 1,
    Empty = 2,
    Invalid = 3,
    Failed = 4
}
