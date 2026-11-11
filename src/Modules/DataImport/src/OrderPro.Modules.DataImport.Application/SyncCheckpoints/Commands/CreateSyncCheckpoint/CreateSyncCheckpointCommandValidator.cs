using FluentValidation;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;

internal sealed class CreateSyncCheckpointCommandValidator : AbstractValidator<CreateSyncCheckpointCommand>
{
    public CreateSyncCheckpointCommandValidator()
    {
        RuleFor(x => x.SourceCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PublicationBatchId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BatchSize).GreaterThan(0);
        RuleFor(x => x.TotalRecords)
            .GreaterThanOrEqualTo(0)
            .When(x => x.TotalRecords.HasValue);
    }
}
