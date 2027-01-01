using OrderPro.BuildingBlocks.Application.Composition;
using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Application.Security;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Application.PublicApi;

[ModulePublicApi(typeof(INotificationSendApi))]
internal sealed class NotificationSendApi(ISender sender, INotificationCaller caller) : INotificationSendApi
{
    public const string SendPermission = "notification-send";

    public async Task<Result<int>> EnqueueVisitSmsAsync(
        Guid userId, string message, string idempotencyKey, CancellationToken cancellationToken)
    {
        Result<ClaimsPrincipal> access = await caller.AuthorizeAsync(SendPermission, cancellationToken);
        return access.IsFailure
            ? Result.Failure<int>(access.Error)
            : await sender.Send(new EnqueueSmsCommand(
                [userId], null, message, null, idempotencyKey, NotificationPurpose.Marketing, ActorName(access.Value)),
                cancellationToken);
    }

    public async Task<Result<int>> EnqueueCampaignPushAsync(CampaignPush request, CancellationToken cancellationToken)
    {
        Result<ClaimsPrincipal> access = await caller.AuthorizeAsync(SendPermission, cancellationToken);
        return access.IsFailure
            ? Result.Failure<int>(access.Error)
            : await sender.Send(new EnqueuePushCommand(
                request.UserIds, request.Broadcast, request.Title, request.Body, request.ClickPath, request.MediaPath,
                request.CorrelationId, request.IdempotencyKey, NotificationPurpose.Marketing, ActorName(access.Value)),
                cancellationToken);
    }

    internal static string? ActorName(ClaimsPrincipal principal) =>
        principal.FindFirst("sub")?.Value ?? principal.Identity?.Name;
}

internal sealed class NotificationReminderApi(ISender sender, NotificationInternalOptions options) : INotificationReminderApi
{
    public Task<Result<int>> EnqueueGpsReminderAsync(string internalKey, GpsReminder request, CancellationToken cancellationToken) =>
        InternalServiceKey.Matches(internalKey, options.InternalApiKey)
            ? sender.Send(new EnqueuePushCommand(
                request.UserIds, false, request.Title, request.Body, request.ClickPath, null, request.CorrelationId,
                request.IdempotencyKey, NotificationPurpose.Transactional, "fieldsales-gps-reminder"), cancellationToken)
            : Task.FromResult(Result.Failure<int>(Error.Unauthorized("Notification.InternalKey", "Internal key is required.")));
}

[ModulePublicApi(typeof(INotificationSelfFollowupApi))]
internal sealed class NotificationSelfFollowupApi(INotificationCaller caller, SelfFollowupEnqueuer enqueuer)
    : INotificationSelfFollowupApi
{
    public async Task<Result<SelfFollowupCounts>> EnqueueAsync(
        Guid userId, SelfFollowup request, CancellationToken cancellationToken)
    {
        Result<ClaimsPrincipal> access = await caller.AuthorizeAsync(null, cancellationToken);
        if (access.IsFailure)
        {
            return Result.Failure<SelfFollowupCounts>(access.Error);
        }

        ClaimsPrincipal principal = access.Value;
        string? subject = principal.FindFirst("sub")?.Value ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(subject, out Guid authenticatedUser))
        {
            return Result.Failure<SelfFollowupCounts>(Error.Unauthorized("Notification.Subject", "Authenticated user is required."));
        }

        if (authenticatedUser != userId)
        {
            return Result.Failure<SelfFollowupCounts>(Error.Forbidden("Notification.Subject", "Only the authenticated user can receive this follow-up."));
        }

        return await enqueuer.EnqueueAsync(userId, NotificationSendApi.ActorName(principal), request, cancellationToken);
    }
}
