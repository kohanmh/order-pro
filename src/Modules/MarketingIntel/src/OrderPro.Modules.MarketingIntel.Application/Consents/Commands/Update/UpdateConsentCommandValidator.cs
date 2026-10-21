using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Update;

internal sealed class UpdateConsentCommandValidator : AbstractValidator<UpdateConsentCommand>
{
    public UpdateConsentCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Destination).MaximumLength(200);
        RuleFor(x => x.Source).MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(255);
    }
}
