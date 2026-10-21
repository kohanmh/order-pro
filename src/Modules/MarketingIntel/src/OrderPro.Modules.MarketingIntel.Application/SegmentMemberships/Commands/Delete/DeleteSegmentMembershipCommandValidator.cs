using FluentValidation;

namespace OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Commands.Delete;

internal sealed class DeleteSegmentMembershipCommandValidator : AbstractValidator<DeleteSegmentMembershipCommand>
{
    public DeleteSegmentMembershipCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
