using FluentValidation;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Commands.UpdateBriefing;

internal sealed class UpdateBriefingCommandValidator : AbstractValidator<UpdateBriefingCommand>
{
    public UpdateBriefingCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Details.CreatedBy).NotEmpty();
        RuleFor(x => x.Details.MaxDiscountPercent).NotNull();
    }
}
