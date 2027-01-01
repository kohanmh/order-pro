using System.Linq.Expressions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.UnitTests;

// Test-only adapter keeps the existing scripted fixture state shared across typed ports.
internal interface ITestAssistantRepository : IAssistantRepository, IConversationCommandRepository, IAgentTurnCommandRepository, IConversationMessageCommandRepository, ICustomerMemoryCommandRepository, ICheckoutPreviewCommandRepository
{
    Task<Conversation?> IGenericCommandRepository<Conversation, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => GetConversationAsync(id, cancellationToken);
    Task<bool> IGenericCommandRepository<Conversation, Guid>.ExistsAsync(Expression<Func<Conversation, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IGenericCommandRepository<Conversation, Guid>.Add(Conversation entity) => AddConversation(entity);
    void IGenericCommandRepository<Conversation, Guid>.Delete(Conversation entity) => throw new NotSupportedException();
    Task<Conversation?> IConversationCommandRepository.GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => ((IAssistantRepository)this).GetOpenConversationAsync(userId, customerId, storeId, cancellationToken);
    Task<IReadOnlyList<Conversation>> IConversationCommandRepository.ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => ((IAssistantRepository)this).ListStaleLeasedConversationsAsync(olderThanUtc, limit, cancellationToken);
    Task<int> IConversationCommandRepository.PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => ((IAssistantRepository)this).PurgeClosedConversationsAsync(olderThanUtc, cancellationToken);
    Task<AgentTurn?> IGenericCommandRepository<AgentTurn, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => GetTurnAsync(id, cancellationToken);
    Task<bool> IGenericCommandRepository<AgentTurn, Guid>.ExistsAsync(Expression<Func<AgentTurn, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IGenericCommandRepository<AgentTurn, Guid>.Add(AgentTurn entity) => AddTurn(entity);
    void IGenericCommandRepository<AgentTurn, Guid>.Delete(AgentTurn entity) => throw new NotSupportedException();
    Task<AgentTurn?> IAgentTurnCommandRepository.GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) => ((IAssistantRepository)this).GetTurnByRequestIdAsync(conversationId, requestId, cancellationToken);
    Task<AgentTurn?> IAgentTurnCommandRepository.GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) => ((IAssistantRepository)this).GetProcessingTurnAsync(conversationId, cancellationToken);
    Task<IReadOnlyList<AgentTurn>> IAgentTurnCommandRepository.ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => ((IAssistantRepository)this).ListOrphanedTurnsAsync(olderThanUtc, limit, cancellationToken);
    Task<ConversationMessage?> IGenericCommandRepository<ConversationMessage, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<bool> IGenericCommandRepository<ConversationMessage, Guid>.ExistsAsync(Expression<Func<ConversationMessage, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IGenericCommandRepository<ConversationMessage, Guid>.Add(ConversationMessage entity) => AddMessage(entity);
    void IGenericCommandRepository<ConversationMessage, Guid>.Delete(ConversationMessage entity) => throw new NotSupportedException();
    Task<IReadOnlyList<ConversationMessage>> IConversationMessageCommandRepository.ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken) => ((IAssistantRepository)this).ListMessagesForConversationAsync(conversationId, limit, cancellationToken);
    Task<int> IConversationMessageCommandRepository.PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => ((IAssistantRepository)this).PurgeToolMessagesAsync(olderThanUtc, cancellationToken);
    Task<CustomerMemory?> IGenericCommandRepository<CustomerMemory, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => GetMemoryAsync(id, cancellationToken);
    Task<bool> IGenericCommandRepository<CustomerMemory, Guid>.ExistsAsync(Expression<Func<CustomerMemory, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IGenericCommandRepository<CustomerMemory, Guid>.Add(CustomerMemory entity) => AddMemory(entity);
    void IGenericCommandRepository<CustomerMemory, Guid>.Delete(CustomerMemory entity) => RemoveMemory(entity);
    Task<IReadOnlyList<CustomerMemory>> ICustomerMemoryCommandRepository.ListActiveMemoriesAsync(Guid customerId, Guid storeId, DateTime now, int limit, CancellationToken cancellationToken) => ((IAssistantRepository)this).ListActiveMemoriesAsync(customerId, storeId, now, limit, cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ICustomerMemoryCommandRepository.ListCustomerMemoriesAsync(Guid customerId, Guid storeId, DateTime now, CancellationToken cancellationToken) => ((IAssistantRepository)this).ListCustomerMemoriesAsync(customerId, storeId, now, cancellationToken);
    Task<int> ICustomerMemoryCommandRepository.PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => ((IAssistantRepository)this).PurgeRejectedMemoriesAsync(olderThanUtc, cancellationToken);
    Task<CheckoutPreview?> IGenericCommandRepository<CheckoutPreview, Guid>.GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
    Task<bool> IGenericCommandRepository<CheckoutPreview, Guid>.ExistsAsync(Expression<Func<CheckoutPreview, bool>> predicate, CancellationToken cancellationToken) => throw new NotSupportedException();
    void IGenericCommandRepository<CheckoutPreview, Guid>.Add(CheckoutPreview entity) => AddCheckoutPreview(entity);
    void IGenericCommandRepository<CheckoutPreview, Guid>.Delete(CheckoutPreview entity) => throw new NotSupportedException();
    Task<CheckoutPreview?> ICheckoutPreviewCommandRepository.GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) => ((IAssistantRepository)this).GetCheckoutPreviewByTokenAsync(token, cancellationToken);
}
