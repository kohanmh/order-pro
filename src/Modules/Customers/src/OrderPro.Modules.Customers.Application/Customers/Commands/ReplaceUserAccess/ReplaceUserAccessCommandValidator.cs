using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ReplaceUserAccess;

internal sealed class ReplaceUserAccessCommandValidator : AbstractValidator<ReplaceUserAccessCommand>
{
    public ReplaceUserAccessCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
    }
}
