using FluentValidation;
using OrderPro.Modules.DataImport.Domain.ImportRecords;

namespace OrderPro.Modules.DataImport.Application.ImportRecords.Commands.UpdateImportRecord;

internal sealed class UpdateImportRecordCommandValidator : AbstractValidator<UpdateImportRecordCommand>
{
    public UpdateImportRecordCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum()
            .Must(status => status is ImportRecordStatus.Processing
                or ImportRecordStatus.Succeeded
                or ImportRecordStatus.Failed
                or ImportRecordStatus.Skipped)
            .WithMessage("Status must be a valid import record transition target.");
        RuleFor(x => x.LastError).MaximumLength(ImportRecord.MaxLastErrorLength);
    }
}
