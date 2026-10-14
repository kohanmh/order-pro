using FluentValidation;
using OrderPro.Modules.Pricing.Domain.Upload;

namespace OrderPro.Modules.Pricing.Application.Upload.Commands.UploadFile;

internal sealed class UploadFileCommandValidator : AbstractValidator<UploadFileCommand>
{
    public UploadFileCommandValidator()
    {
        RuleFor(command => command.Content)
            .NotNull()
            .Must(content => content.Length > 0 && content.Length <= PricingImagePolicy.MaxBytes);
        RuleFor(command => command.FileName).NotEmpty().MaximumLength(260);
        RuleFor(command => command.Group).NotEmpty().MaximumLength(32);
    }
}
