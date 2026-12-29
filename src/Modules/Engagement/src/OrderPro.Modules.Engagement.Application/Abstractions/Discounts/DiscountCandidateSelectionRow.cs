namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

/// <summary>
/// Candidate row returned by the scoped selection query. A restricted scheme
/// that survives the query is matched to the current customer.
/// </summary>
internal sealed record DiscountCandidateSelectionRow(
    Guid DiscountId,
    bool HasCustomerRestrictions);
