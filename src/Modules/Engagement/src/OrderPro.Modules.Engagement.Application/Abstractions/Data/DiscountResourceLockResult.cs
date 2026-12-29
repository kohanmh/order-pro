namespace OrderPro.Modules.Engagement.Application.Abstractions.Data;

public sealed record DiscountResourceLockResult(
    bool Granted,
    int ResultCode,
    string Outcome,
    string? ResourceType,
    long WaitMilliseconds);
