using OrderPro.Modules.Assistant.Application.Conversations.Queries;
using OrderPro.Modules.Assistant.Application.Turns.Queries;
using OrderPro.Modules.Assistant.Application.Messages.Queries;
using OrderPro.Modules.Assistant.Application.Memories.Queries;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;

internal sealed class ListConversationsQueryHandler(
    IConversationQueryRepository conversationRepository,
    ICustomerDirectoryApi customers,
    IIdentityUserDirectoryApi identity)
    : IQueryHandler<ListConversationsQuery, PaginatedResult<ListedConversation>>
{
    public async Task<Result<PaginatedResult<ListedConversation>>> Handle(
        ListConversationsQuery request,
        CancellationToken cancellationToken)
    {
        ConversationStatus? status = Enum.TryParse(request.Status, true, out ConversationStatus parsed) ? parsed : null;
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedCustomerIds = [];
        Guid[] matchedUserIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customers.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(customersTask, usersTask, storesTask);
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
        }

        (IReadOnlyList<Conversation> items, int total) = await conversationRepository.SearchConversationsAsync(
            page,
            pageSize,
            userId: null,
            customerId: null,
            storeId: null,
            status,
            search,
            matchedCustomerIds,
            matchedUserIds,
            matchedStoreIds,
            cancellationToken);

        Guid[] customerIds = [.. items.Select(item => item.CustomerId)];
        Guid[] userIds = [.. items.Select(item => item.UserId)];
        Guid[] storeIds = [.. items.Select(item => item.StoreId)];

        IReadOnlyDictionary<Guid, string> customerNames =
            await customers.GetCustomerNamesAsync(customerIds, cancellationToken);
        IReadOnlyDictionary<Guid, string> storeNames =
            await customers.GetStoreNamesAsync(storeIds, cancellationToken);
        IReadOnlyDictionary<Guid, IdentityUserLookup> users =
            await identity.GetUsersByIdsAsync(userIds, cancellationToken);

        return new PaginatedResult<ListedConversation>(
            items.Select(item => new ListedConversation(
                item.Id,
                item.Title,
                new AssistantPartyRef(item.CustomerId, NameOrEmpty(customerNames, item.CustomerId)),
                new AssistantPartyRef(item.UserId, UserDisplayName(users, item.UserId)),
                new AssistantPartyRef(item.StoreId, NameOrEmpty(storeNames, item.StoreId)),
                item.Status.ToString(),
                item.UpdatedAtUtc)).ToList(),
            page,
            pageSize,
            total);
    }

    private static string NameOrEmpty(IReadOnlyDictionary<Guid, string> names, Guid id) =>
        id != Guid.Empty && names.TryGetValue(id, out string? name) ? name : string.Empty;

    private static string UserDisplayName(IReadOnlyDictionary<Guid, IdentityUserLookup> users, Guid id)
    {
        if (id == Guid.Empty || !users.TryGetValue(id, out IdentityUserLookup? user))
        {
            return string.Empty;
        }

        string combined = $"{user.FirstName} {user.LastName}".Trim();
        return combined.Length > 0 ? combined : user.Mobile ?? string.Empty;
    }
}
