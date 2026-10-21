using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.AddSegmentMember;

internal sealed class AddSegmentMemberCommandValidator : AbstractValidator<AddSegmentMemberCommand>
{
    public AddSegmentMemberCommandValidator()
    {
        RuleFor(x => x.SegmentId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(255);
    }
}
