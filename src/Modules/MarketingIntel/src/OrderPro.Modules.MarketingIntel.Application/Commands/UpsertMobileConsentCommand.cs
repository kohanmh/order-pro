using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Commands;

public sealed record UpsertMobileConsentCommand(
    Guid UserId,
    Guid? CustomerId,
    string Channel,
    string Status) : ICommand<Guid>;

internal sealed class UpsertMobileConsentCommandHandler(
    IMarketingIntelRepository store,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpsertMobileConsentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertMobileConsentCommand request, CancellationToken cancellationToken)
    {
        if (!TryParseChannel(request.Channel, out IntelChannel channel)
            || !TryParseDecision(request.Status, out ConsentDecision decision))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        DateTime now = clock.UtcNow;
        ConsentRecord? existing = await store.LatestConsentAsync(
            request.UserId,
            string.Empty,
            channel,
            ConsentPurpose.Marketing,
            cancellationToken);
        if (existing is not null)
        {
            existing.ApplyDecision(decision, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return existing.Id;
        }

        var consent = ConsentRecord.Record(request.UserId, null, channel, decision, now);
        store.AddConsent(consent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return consent.Id;
    }

    private static bool TryParseChannel(string? value, out IntelChannel channel)
    {
        channel = default;
        string text = (value ?? string.Empty).Trim().ToLowerInvariant();
        channel = text switch
        {
            "sms" => IntelChannel.Sms,
            "email" => IntelChannel.Email,
            "push" => IntelChannel.Push,
            "web" => IntelChannel.Web,
            _ => default
        };
        return text is "sms" or "email" or "push" or "web";
    }

    private static bool TryParseDecision(string? value, out ConsentDecision decision)
    {
        string text = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (text is "granted" or "grant")
        {
            decision = ConsentDecision.Granted;
            return true;
        }

        if (text is "revoked" or "denied" or "deny")
        {
            decision = ConsentDecision.Denied;
            return true;
        }

        decision = default;
        return false;
    }
}
