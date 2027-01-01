using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Application.Visits.Commands.ScheduleVisit;

internal sealed class ScheduleVisitCommandHandler(IVisitSlotCommandRepository visits, IUnitOfWork unitOfWork)
    : ICommandHandler<ScheduleVisitCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ScheduleVisitCommand request, CancellationToken cancellationToken)
    {
        Result<VisitChannel> channel = ParseChannel(request.Channel);
        if (channel.IsFailure)
        {
            return Result.Failure<Guid>(channel.Error);
        }

        Result<VisitSlot> created = VisitSlot.Schedule(
            request.VisitorUserId,
            request.CustomerId,
            request.StartsAtUtc,
            request.EndsAtUtc,
            request.StoreId,
            channel.Value,
            request.BriefingId,
            request.OpportunityId,
            request.JourneyRunId);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        visits.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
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
