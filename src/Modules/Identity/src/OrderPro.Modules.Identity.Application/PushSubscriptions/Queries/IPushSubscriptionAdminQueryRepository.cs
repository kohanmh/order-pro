using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscriptions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscription;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;

namespace OrderPro.Modules.Identity.Application.PushSubscriptions.Queries;

internal interface IPushSubscriptionAdminQueryRepository : IQueryRepository
{
    Task<PushSubscriptionAdminResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<PushSubscriptionAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<NotificationContactRow>> GetContactsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<PushSubscriptionResponse>> GetActiveByUserIdsAsync(IReadOnlyList<Guid> ids, CancellationToken cancellationToken);
    Task<IReadOnlyList<PushSubscriptionResponse>> GetActivePageAsync(Guid afterId, int take, CancellationToken cancellationToken);
}

internal sealed record NotificationContactRow(Guid Id, string Mobile, string? Email);
