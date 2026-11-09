using FluentValidation;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.CreateSyncCheckpoint;

internal sealed class CreateSyncCheckpointCommandValidator : AbstractValidator<CreateSyncCheckpointCommand>
{
    public CreateSyncCheckpointCommandValidator()
    {
        RuleFor(x => x.SourceCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CheckpointJson).NotEmpty();
    }
}
