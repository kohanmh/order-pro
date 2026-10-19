using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.GetMobileHistory;

public sealed record MobileHistoryMessage(Guid Id, string Role, string Body, DateTime CreatedAtUtc, string? ToolName);

public sealed record MobileHistoryResponse(
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<MobileHistoryMessage> Messages);

public sealed record GetMobileHistoryQuery(
    Guid UserId,
    Guid ConversationId,
    Guid CustomerId,
    Guid StoreId) : IQuery<MobileHistoryResponse>;
