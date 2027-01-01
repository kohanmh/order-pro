using OrderPro.Modules.MarketingIntel.Domain.Audit;
using OrderPro.Modules.MarketingIntel.Domain.Consents;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.MobileConsent;

internal sealed class UpsertMobileConsentCommandHandler(
    IConsentRecordCommandRepository consentRecordCommands,
    IIntelAuditLogCommandRepository intelAuditLogCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpsertMobileConsentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(UpsertMobileConsentCommand request, CancellationToken cancellationToken)
    {
        if (!TryParseChannel(request.Channel, out IntelChannel channel)
            || !TryParsePurpose(request.Purpose, out ConsentPurpose purpose)
            || !TryParseDecision(request.Status, out ConsentDecision decision))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        if (purpose == ConsentPurpose.Transactional)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.TransactionalLocked);
        }

        DateTime now = clock.UtcNow;
        ConsentRecord? existing = await consentRecordCommands.LatestConsentAsync(
            request.UserId,
            string.Empty,
            channel,
            purpose,
            cancellationToken);
        Guid id;
        if (existing is not null)
        {
            existing.ApplyDecision(decision, now);
            id = existing.Id;
        }
        else
        {
            var consent = ConsentRecord.Record(request.UserId, null, channel, decision, now, purpose);
            consentRecordCommands.Add(consent);
            id = consent.Id;
        }

        intelAuditLogCommands.Add(IntelAuditLog.Record(
            request.UserId,
            "consent.upsert",
            $"{purpose}:{channel}:{decision}",
            now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return id;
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

    private static bool TryParsePurpose(string? value, out ConsentPurpose purpose)
    {
        purpose = default;
        string text = (value ?? string.Empty).Trim().ToLowerInvariant();
        purpose = text switch
        {
            "marketing" => ConsentPurpose.Marketing,
            "personalization" => ConsentPurpose.Personalization,
            "analytics" => ConsentPurpose.Analytics,
            "transactional" => ConsentPurpose.Transactional,
            _ => default
        };
        return text is "marketing" or "personalization" or "analytics" or "transactional";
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
