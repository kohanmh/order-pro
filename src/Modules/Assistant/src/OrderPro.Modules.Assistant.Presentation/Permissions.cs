namespace OrderPro.Modules.Assistant.Presentation;

internal static class Permissions
{
    internal const string ViewAudit = "assistant-audit-read";
    internal const string ManageMemory = "assistant-memory-manage";
    internal const string CloseConversation = "assistant-conversation-close";

    /// <summary>Customer app: assistant chat/memory/checkout assist.</summary>
    internal const string CustomerAssistantWrite = "customer-assistant:write";

    /// <summary>Same checkout write permission used by Ordering HTTP.</summary>
    internal const string CustomerCheckoutWrite = "customer-checkout:write";
}
