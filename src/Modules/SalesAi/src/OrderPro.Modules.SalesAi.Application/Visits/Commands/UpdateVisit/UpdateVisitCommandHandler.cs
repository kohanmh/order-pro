using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.UpdateVisit;

internal sealed class UpdateVisitCommandHandler(IVisitSlotCommandRepository visits, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<UpdateVisitCommand>
{
    public async Task<Result> Handle(UpdateVisitCommand request, CancellationToken cancellationToken)
    {
        VisitSlot? visit = await visits.GetByIdAsync(request.Id, cancellationToken);
        if (visit is null)
        {
            return Result.Failure(SalesAiErrors.NotFound);
        }

        Result<VisitChannel> channel = ParseChannel(request.Channel);
        if (channel.IsFailure)
        {
            return Result.Failure(channel.Error);
        }

        Result updated = visit.Update(
            request.VisitorUserId,
            request.CustomerId,
            request.StartsAtUtc,
            request.EndsAtUtc,
            clock.UtcNow,
            request.StoreId,
            request.BriefingId,
            request.OpportunityId,
            request.JourneyRunId,
            string.IsNullOrWhiteSpace(request.Channel) ? null : channel.Value,
            request.MetadataJson,
            request.FollowupJson,
            request.Outcome);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private static Result<VisitChannel> ParseChannel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return VisitChannel.Both;
        }

        string compact = string.Concat(value.Where(char.IsAsciiLetterOrDigit));
        if (Enum.TryParse(compact, ignoreCase: true, out VisitChannel parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        return compact.ToLowerInvariant() switch
        {
            "sms" => VisitChannel.Sms,
            "push" => VisitChannel.Push,
            "none" => VisitChannel.None,
            "both" => VisitChannel.Both,
            _ => Result.Failure<VisitChannel>(SalesAiErrors.Invalid)
        };
    }
}
