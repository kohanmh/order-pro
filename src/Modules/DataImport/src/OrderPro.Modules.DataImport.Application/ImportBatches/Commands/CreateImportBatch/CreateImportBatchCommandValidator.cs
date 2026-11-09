using FluentValidation;

namespace OrderPro.Modules.DataImport.Application.ImportBatches.Commands.CreateImportBatch;

internal sealed class CreateImportBatchCommandValidator : AbstractValidator<CreateImportBatchCommand>
{
    public CreateImportBatchCommandValidator()
    {
        RuleFor(x => x.SourceCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.EntityType).NotEmpty().MaximumLength(100);
        RuleFor(x => x.SourceBatchId).MaximumLength(200);
    }
}
