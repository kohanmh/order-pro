using OrderPro.Modules.Assistant.Application.Conversations.Queries.ListConversations;
using OrderPro.Modules.Assistant.Application.Turns.Queries.ListTurns;

namespace OrderPro.Modules.Assistant.UnitTests;

public sealed class AdminListSearchContractTests
{
    [Fact]
    public void Conversation_and_turn_list_queries_expose_SearchTerm()
    {
        Assert.Contains(
            nameof(ListConversationsQuery.SearchTerm),
            typeof(ListConversationsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(
            nameof(ListTurnsQuery.SearchTerm),
            typeof(ListTurnsQuery).GetProperties().Select(property => property.Name));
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
    }
}
