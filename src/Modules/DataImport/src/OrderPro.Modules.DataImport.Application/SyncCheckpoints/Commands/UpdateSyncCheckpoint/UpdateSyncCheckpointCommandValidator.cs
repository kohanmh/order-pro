using FluentValidation;

namespace OrderPro.Modules.DataImport.Application.SyncCheckpoints.Commands.UpdateSyncCheckpoint;

internal sealed class UpdateSyncCheckpointCommandValidator : AbstractValidator<UpdateSyncCheckpointCommand>
{
    public UpdateSyncCheckpointCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.CheckpointJson).NotEmpty();
        RuleFor(x => x.SuccessfulSyncAt).NotEmpty();
    }
}
