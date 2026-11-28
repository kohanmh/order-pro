using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Directory;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;

internal sealed class ListConversationsQueryHandler(
    IAssistantRepository store,
    IAssistantDirectoryClient directory)
    : IQueryHandler<ListConversationsQuery, PaginatedAssistantResult<ListedConversation>>
{
    public async Task<Result<PaginatedAssistantResult<ListedConversation>>> Handle(
        ListConversationsQuery request,
        CancellationToken cancellationToken)
    {
        ConversationStatus? status = Enum.TryParse(request.Status, true, out ConversationStatus parsed) ? parsed : null;
        (int page, int pageSize, _) = PagingNormalizer.Normalize(request.Page, request.PageSize, string.Empty);
        (IReadOnlyList<Conversation> items, int total) = await store.SearchConversationsAsync(
            page,
            pageSize,
            userId: null,
            customerId: null,
            storeId: null,
            status,
            cancellationToken);

        IReadOnlyDictionary<Guid, string> customers = await directory.GetCustomerNamesAsync(
            items.Select(item => item.CustomerId).ToArray(),
            request.Bearer,
            cancellationToken);
        IReadOnlyDictionary<Guid, string> users = await directory.GetUserNamesAsync(
            items.Select(item => item.UserId).ToArray(),
            request.Bearer,
            cancellationToken);
        IReadOnlyDictionary<Guid, string> stores = await directory.GetStoreNamesAsync(
            items.Select(item => item.StoreId).ToArray(),
            request.Bearer,
            cancellationToken);

        return new PaginatedAssistantResult<ListedConversation>(
            items.Select(item => new ListedConversation(
                item.Id,
                item.Title,
                new AssistantPartyRef(item.CustomerId, NameOrEmpty(customers, item.CustomerId)),
                new AssistantPartyRef(item.UserId, NameOrEmpty(users, item.UserId)),
                new AssistantPartyRef(item.StoreId, NameOrEmpty(stores, item.StoreId)),
                item.Status.ToString(),
                item.UpdatedAtUtc)).ToArray(),
            total,
            page,
            pageSize);
    }

    private static string NameOrEmpty(IReadOnlyDictionary<Guid, string> names, Guid id) =>
        id != Guid.Empty && names.TryGetValue(id, out string? name) ? name : string.Empty;
}
