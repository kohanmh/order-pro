using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Update;

internal sealed class UpdateSegmentMembershipCommandValidator : AbstractValidator<UpdateSegmentMembershipCommand>
{
    public UpdateSegmentMembershipCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(255);
    }
}
