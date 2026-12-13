namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Customer/model-facing orderability labels. Raw warehouse quantities never leave the backend.
/// </summary>
internal static class AssistantOrderability
{
    internal const string OrderableForRequested = "orderable_for_requested_quantity";
    internal const string NotOrderableForRequested = "not_orderable_for_requested_quantity";
    internal const string Unverified = "availability_unverified";

    internal static string FromDecision(bool? orderable) =>
        orderable switch
        {
            true => OrderableForRequested,
            false => NotOrderableForRequested,
            null => Unverified
        };
}
