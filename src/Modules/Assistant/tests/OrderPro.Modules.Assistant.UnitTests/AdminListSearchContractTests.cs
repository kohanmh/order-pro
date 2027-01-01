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


        Assert.Contains(
            typeof(OrderPro.Modules.Assistant.Application.Conversations.Queries.IConversationQueryRepository).GetMethod(nameof(OrderPro.Modules.Assistant.Application.Conversations.Queries.IConversationQueryRepository.SearchConversationsAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            typeof(OrderPro.Modules.Assistant.Application.Turns.Queries.IAgentTurnQueryRepository).GetMethod(nameof(OrderPro.Modules.Assistant.Application.Turns.Queries.IAgentTurnQueryRepository.SearchTurnsAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            typeof(OrderPro.Modules.Assistant.Application.Messages.Queries.IConversationMessageQueryRepository).GetMethod(nameof(OrderPro.Modules.Assistant.Application.Messages.Queries.IConversationMessageQueryRepository.SearchMessagesAsync))!
                .GetParameters()
                .Select(parameter => parameter.Name),
            name => name == "searchTerm");
        Assert.Contains(
            typeof(OrderPro.Modules.Assistant.Application.Memories.Queries.ICustomerMemoryQueryRepository).GetMethod(nameof(OrderPro.Modules.Assistant.Application.Memories.Queries.ICustomerMemoryQueryRepository.SearchMemoriesAsync))!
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

        string repository = InfrastructureSource("Conversations", "Queries", "ConversationQueryRepository.cs");
        Assert.Contains("CHARINDEX(@Term,c.Title)", repository, StringComparison.Ordinal);
        Assert.Contains("CONVERT(varchar(36),c.Id)", repository, StringComparison.Ordinal);
        Assert.Contains("CONVERT(varchar(36),c.CustomerId)", repository, StringComparison.Ordinal);
        Assert.Contains("c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds)", repository, StringComparison.Ordinal);
        Assert.Contains("c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds)", repository, StringComparison.Ordinal);
        Assert.Contains("c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds)", repository, StringComparison.Ordinal);
    }

    [Fact]
    public void Messages_search_matches_body_role_tool_title_and_ids()
    {
        string source = InfrastructureSource("Messages", "Queries", "ConversationMessageQueryRepository.cs");
        Assert.Contains("CHARINDEX(@Term,c.Body)", source, StringComparison.Ordinal);
        Assert.Contains("CHARINDEX(@Term,c.Role)", source, StringComparison.Ordinal);
        Assert.Contains("CHARINDEX(@Term,c.ToolName)", source, StringComparison.Ordinal);
        Assert.Contains("CHARINDEX(@Term,conversation.Title)", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(varchar(36),c.ConversationId)", source, StringComparison.Ordinal);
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

        string repository = InfrastructureSource("Memories", "Queries", "CustomerMemoryQueryRepository.cs");
        Assert.Contains("CHARINDEX(@Term,c.Content)", repository, StringComparison.Ordinal);
        Assert.Contains("CHARINDEX(@Term,c.Category)", repository, StringComparison.Ordinal);
        Assert.Contains("CHARINDEX(@Term,c.Status)", repository, StringComparison.Ordinal);
        Assert.Contains("c.CustomerId IN (SELECT [value] FROM OPENJSON(@CustomerIds)", repository, StringComparison.Ordinal);
        Assert.Contains("c.StoreId IN (SELECT [value] FROM OPENJSON(@StoreIds)", repository, StringComparison.Ordinal);
        Assert.Contains("c.UserId IN (SELECT [value] FROM OPENJSON(@UserIds)", repository, StringComparison.Ordinal);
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
