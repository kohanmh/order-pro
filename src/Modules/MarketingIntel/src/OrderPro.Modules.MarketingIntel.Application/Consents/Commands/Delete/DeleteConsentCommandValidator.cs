using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Delete;

internal sealed class DeleteConsentCommandValidator : AbstractValidator<DeleteConsentCommand>
{
    public DeleteConsentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
