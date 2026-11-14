using FluentValidation;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

internal sealed class UpdateSyncCheckpointCommandValidator : AbstractValidator<UpdateSyncCheckpointCommand>
{
    public UpdateSyncCheckpointCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.LastProcessedPage).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ExtractedRecords).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.LastProcessedId)
            .NotEmpty()
            .When(x => x.Status == SyncCheckpointStatus.Processing && x.ExtractedRecords > 0);
    }
}
