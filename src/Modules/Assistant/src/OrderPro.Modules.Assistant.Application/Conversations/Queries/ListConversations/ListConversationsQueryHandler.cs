using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;

internal sealed class ListConversationsQueryHandler(
    IAssistantRepository store,
    ICustomerApi customers,
    IIdentityApi identity)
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
        (IReadOnlyList<Conversation> items, int total) = await store.SearchConversationsAsync(
            page,
            pageSize,
            userId: null,
            customerId: null,
            storeId: null,
            status,
            term.Length == 0 ? null : term,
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
