using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Messages.Queries.ListMessages;

internal sealed class ListMessagesQueryHandler(IAssistantRepository store)
    : IQueryHandler<ListMessagesQuery, PaginatedAssistantResult<ListedMessage>>
{
    public async Task<Result<PaginatedAssistantResult<ListedMessage>>> Handle(
        ListMessagesQuery request,
        CancellationToken cancellationToken)
    {
        MessageRole? role = Enum.TryParse(request.Role, true, out MessageRole parsed) ? parsed : null;
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        (IReadOnlyList<ConversationMessage> items, int total) = await store.SearchMessagesAsync(
            page,
            pageSize,
            request.ConversationId,
            role,
            request.ToolName,
            cancellationToken);
        IReadOnlyList<Conversation> conversations = await store.ListConversationsByIdsAsync(
            items.Select(item => item.ConversationId).Distinct().ToArray(),
            cancellationToken);
        var titles = conversations.ToDictionary(item => item.Id, item => item.Title);
        return new PaginatedAssistantResult<ListedMessage>(
            items.Select(item => new ListedMessage(
                item.Id,
                new AssistantConversationRef(
                    item.ConversationId,
                    titles.TryGetValue(item.ConversationId, out string? title) ? title : string.Empty),
                item.Role.ToString(),
                item.Body,
                item.ToolName,
                item.CreatedAtUtc)).ToArray(),
            total,
            page,
            pageSize);
    }
}
