using OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;
using OrderPro.Modules.Assistant.Application.Memories.Queries.ListMemories;
using OrderPro.Modules.Assistant.Application.Messages.Queries.ListMessages;
using OrderPro.Modules.Assistant.Application.Turns.Queries.ListTurns;
using OrderPro.Modules.Assistant.Application.Memories.Queries.ListCustomerMemories;

namespace OrderPro.Modules.Assistant.UnitTests;

public sealed class AdminListSearchContractTests
{
    [Fact]
    public void Conversation_turn_message_and_memory_list_queries_expose_SearchTerm()
    {
        Assert.Contains(
            nameof(ListConversationsQuery.SearchTerm),
            typeof(ListConversationsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(ListTurnsQuery.SearchTerm),
            typeof(ListTurnsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(ListMessagesQuery.SearchTerm),
            typeof(ListMessagesQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(ListMemoriesQuery.SearchTerm),
            typeof(ListMemoriesQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Repository_search_methods_accept_searchTerm()
    {
        Type repository = typeof(OrderPro.Modules.Assistant.Domain.IAssistantRepository);

        Assert.Contains(
            repository.GetMethod(nameof(OrderPro.Modules.Assistant.Domain.IAssistantRepository.SearchConversationsAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            repository.GetMethod(nameof(OrderPro.Modules.Assistant.Domain.IAssistantRepository.SearchTurnsAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            repository.GetMethod(nameof(OrderPro.Modules.Assistant.Domain.IAssistantRepository.SearchMessagesAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            repository.GetMethod(nameof(OrderPro.Modules.Assistant.Domain.IAssistantRepository.SearchMemoriesAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
    }

    [Fact]
    public void Conversations_search_uses_public_api_names_and_partial_ids()
    {
        string handler = ApplicationSource(
            "Conversations",
            "Queries",
            "ListConversations",
            "ListConversationsQueryHandler.cs");
        Assert.Contains("SearchCustomerIdsAsync(search", handler, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", handler, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", handler, StringComparison.Ordinal);

        string repository = InfrastructureSource("Persistence", "AssistantRepository.cs");
        Assert.Contains("item.Title.Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("item.Id.ToString().Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("item.CustomerId.ToString().Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("customerIds.Contains(item.CustomerId)", repository, StringComparison.Ordinal);
        Assert.Contains("userIds.Contains(item.UserId)", repository, StringComparison.Ordinal);
        Assert.Contains("storeIds.Contains(item.StoreId)", repository, StringComparison.Ordinal);
    }

    [Fact]
    public void Messages_search_matches_body_role_tool_title_and_ids()
    {
        string source = InfrastructureSource("Persistence", "AssistantRepository.cs");
        Assert.Contains("item.Body.Contains(term)", source, StringComparison.Ordinal);
        Assert.Contains("item.Role.ToString().Contains(term)", source, StringComparison.Ordinal);
        Assert.Contains("item.ToolName.Contains(term)", source, StringComparison.Ordinal);
        Assert.Contains("conversation.Title.Contains(term)", source, StringComparison.Ordinal);
        Assert.Contains("item.ConversationId.ToString().Contains(term)", source, StringComparison.Ordinal);
        Assert.Contains("request.ConversationId", ApplicationSource(
            "Messages",
            "Queries",
            "ListMessages",
            "ListMessagesQueryHandler.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Memories_search_keeps_scope_filters_and_matches_names()
    {
        string handler = ApplicationSource(
            "Memories",
            "Queries",
            "ListMemories",
            "ListMemoriesQueryHandler.cs");
        Assert.Contains("SearchCustomerIdsAsync(search", handler, StringComparison.Ordinal);
        Assert.Contains("SearchStoreIdsAsync(search", handler, StringComparison.Ordinal);
        Assert.Contains("SearchUserIdsAsync(search", handler, StringComparison.Ordinal);
        Assert.Contains("request.CustomerId", handler, StringComparison.Ordinal);
        Assert.Contains("request.StoreId", handler, StringComparison.Ordinal);

        string repository = InfrastructureSource("Persistence", "AssistantRepository.cs");
        Assert.Contains("item.Content.Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("item.Category.ToString().Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("item.Status.ToString().Contains(term)", repository, StringComparison.Ordinal);
        Assert.Contains("customerIds.Contains(item.CustomerId)", repository, StringComparison.Ordinal);
        Assert.Contains("storeIds.Contains(item.StoreId)", repository, StringComparison.Ordinal);
        Assert.Contains("userIds.Contains(item.UserId)", repository, StringComparison.Ordinal);
    }

    [Fact]
    public void Customer_memories_search_mapped_response_fields_and_keep_store_scope()
    {
        Assert.Contains(
            nameof(ListCustomerMemoriesQuery.SearchTerm),
            typeof(ListCustomerMemoriesQuery).GetProperties().Select(property => property.Name));
        string handler = ApplicationSource(
            "Memories",
            "Queries",
            "ListCustomerMemories",
            "ListCustomerMemoriesQueryHandler.cs");
        Assert.Contains("IsStoreAccessibleAsync", handler, StringComparison.Ordinal);
        Assert.Contains("request.CustomerId", handler, StringComparison.Ordinal);
        Assert.Contains("request.StoreId", handler, StringComparison.Ordinal);
        Assert.Contains("item.Category.Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("item.Value.Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("item.Status.Contains(term", handler, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", handler, StringComparison.Ordinal);
    }

    private static string ApplicationSource(params string[] relativeParts) =>
        Source(
            ["src", "Modules", "Assistant", "src", "OrderPro.Modules.Assistant.Application", .. relativeParts]);

    private static string InfrastructureSource(params string[] relativeParts) =>
        Source(
            ["src", "Modules", "Assistant", "src", "OrderPro.Modules.Assistant.Infrastructure", .. relativeParts]);

    private static string Source(string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine([dir.FullName, .. relativeParts]);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
