using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Messages.Queries.ListMessages;

internal sealed class ListMessagesQueryHandler(IConversationQueryRepository conversationRepository, IConversationMessageQueryRepository conversationMessageRepository)
    : IQueryHandler<ListMessagesQuery, PaginatedResult<ListedMessage>>
{
    public async Task<Result<PaginatedResult<ListedMessage>>> Handle(
        ListMessagesQuery request,
        CancellationToken cancellationToken)
    {
        MessageRole? role = Enum.TryParse(request.Role, true, out MessageRole parsed) ? parsed : null;
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        (IReadOnlyList<ConversationMessage> items, int total) = await conversationMessageRepository.SearchMessagesAsync(
            page,
            pageSize,
            request.ConversationId,
            role,
            request.ToolName,
            term.Length == 0 ? null : term,
            cancellationToken);
        IReadOnlyList<Conversation> conversations = await conversationRepository.ListConversationsByIdsAsync(
            items.Select(item => item.ConversationId).Distinct().ToArray(),
            cancellationToken);
        var titles = conversations.ToDictionary(item => item.Id, item => item.Title);
        return new PaginatedResult<ListedMessage>(
            items.Select(item => new ListedMessage(
                item.Id,
                new AssistantConversationRef(
                    item.ConversationId,
                    titles.TryGetValue(item.ConversationId, out string? title) ? title : string.Empty),
                item.Role.ToString(),
                item.Body,
                item.ToolName,
                item.CreatedAtUtc)).ToList(),
            page,
            pageSize,
            total);
    }
}
