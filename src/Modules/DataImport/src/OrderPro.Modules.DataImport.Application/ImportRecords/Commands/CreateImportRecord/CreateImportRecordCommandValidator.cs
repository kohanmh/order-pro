using FluentValidation;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.CreateImportRecord;

internal sealed class CreateImportRecordCommandValidator : AbstractValidator<CreateImportRecordCommand>
{
    public CreateImportRecordCommandValidator()
    {
        RuleFor(x => x.BatchId).NotEmpty();
        RuleFor(x => x.ExternalId).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Payload).NotEmpty();
        RuleFor(x => x.SourceVersion).MaximumLength(200);
    }
}
