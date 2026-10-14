using FluentValidation;

namespace OrderPro.Modules.Pricing.Application.Upload.Commands.DeleteTempFile;

internal sealed class DeleteTempFileCommandValidator : AbstractValidator<DeleteTempFileCommand>
{
    public DeleteTempFileCommandValidator()
    {
        RuleFor(command => command.Path).NotEmpty().MaximumLength(1000);
    }
}
