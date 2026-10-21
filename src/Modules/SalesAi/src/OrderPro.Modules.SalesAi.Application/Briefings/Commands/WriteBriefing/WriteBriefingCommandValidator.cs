using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.WriteBriefing;

internal sealed class WriteBriefingCommandValidator : AbstractValidator<WriteBriefingCommand>
{
    public WriteBriefingCommandValidator()
    {
        When(x => x.Details is not null, () =>
        {
            RuleFor(x => x.Details!.CreatedBy).NotEmpty();
            RuleFor(x => x.Details!.MaxDiscountPercent).NotNull();
        });
    }
}
