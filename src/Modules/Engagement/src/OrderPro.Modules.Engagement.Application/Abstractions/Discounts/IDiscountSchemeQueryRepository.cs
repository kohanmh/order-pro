using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Application.Abstractions.Discounts;

internal interface IDiscountSchemeQueryRepository : IQueryRepository
{
    Task<IReadOnlyList<DiscountCandidate>> LoadRunningAsync(DateTime now, bool excludeRequiresCode,
        DiscountSchemeScope? scope = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiscountCandidate>> LoadByIdsAsync(IReadOnlyList<Guid> discountIds,
        Guid? customerId = null, CancellationToken cancellationToken = default);
    Task<DiscountCandidate?> LoadByIdAsync(Guid discountId, Guid? customerId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DiscountCandidate>> LoadAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, bool>> LoadCustomerAudienceAsync(Guid? customerId,
        IReadOnlyCollection<Guid> candidateDiscountIds, CancellationToken cancellationToken);
}