namespace OrderPro.Modules.SalesAi.Application.Policies.Queries.GetSalesPolicies;

public sealed record GetSalesPoliciesRow(
        Guid Id,
        string Name,
        string RuleJson,
        bool IsActive,
        decimal MaxDiscountPercent,
        int MaxOffersPerDay,
        bool AllowCreditOffer);
