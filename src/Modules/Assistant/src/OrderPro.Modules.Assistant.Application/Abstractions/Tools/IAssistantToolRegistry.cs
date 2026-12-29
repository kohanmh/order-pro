namespace OrderPro.Modules.Assistant.Application.Abstractions.Tools;

public sealed record AssistantToolScope(
    Guid UserId,
    Guid CustomerId,
    Guid StoreId,
    Guid TurnId,
    string Bearer,
    IReadOnlyList<Guid>? ShownProductIds = null,
    IReadOnlyList<Guid>? OrderableProductIds = null,
    IReadOnlySet<string>? Permissions = null,
    string? UserMessage = null,
    IReadOnlyList<string>? RecentUserMessages = null,
    bool ExplicitCartWrite = false,
    Guid PricingUserId = default,
    bool IsVisitorSession = false,
    Guid? VisitorVendorBranchId = null);

public sealed record AssistantToolResult(string Name, string ArgumentsJson, string ResultJson, bool Mutating, bool Success);

public interface IAssistantToolRegistry
{
    IReadOnlyList<object> Schemas { get; }

    bool IsKnown(string name);

    bool IsMutating(string name);

    Task<Result<AssistantToolResult>> ExecuteAsync(
        string name,
        string argumentsJson,
        AssistantToolScope scope,
        CancellationToken cancellationToken);

    Task<Result<AssistantToolResult>> ExecuteAddProductsBatchAsync(
        IReadOnlyList<string> argumentsJson,
        AssistantToolScope scope,
        CancellationToken cancellationToken);
}
