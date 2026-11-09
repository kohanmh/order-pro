using FluentValidation;
using OrderPro.Modules.DataImport.Domain.ImportBatches;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.UpdateImportBatch;

internal sealed class UpdateImportBatchCommandValidator : AbstractValidator<UpdateImportBatchCommand>
{
    public UpdateImportBatchCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Status).IsInEnum()
            .Must(status => status is ImportBatchStatus.Processing
                or ImportBatchStatus.Completed
                or ImportBatchStatus.CompletedWithErrors
                or ImportBatchStatus.Failed)
            .WithMessage("Status must be a valid import batch transition target.");
    }
}
