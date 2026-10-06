using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerAccess;

internal sealed class GrantCustomerAccessCommandValidator : AbstractValidator<GrantCustomerAccessCommand>
{
    public GrantCustomerAccessCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Assignments).NotEmpty();
        RuleFor(x => x.Assignments)
            .Must(assignments => assignments.Select(x => x.CustomerId).Distinct().Count() == assignments.Count)
            .When(x => x.Assignments is not null)
            .WithMessage("CustomerId must be unique per assignment.");

        RuleForEach(x => x.Assignments).ChildRules(assignment =>
        {
            assignment.RuleFor(x => x.CustomerId).NotEmpty();
            assignment.RuleFor(x => x.StoreIds).NotNull();
            assignment.RuleFor(x => x.StoreIds)
                .Must(ids => ids.Where(id => id != Guid.Empty).Distinct().Count() == ids.Count(id => id != Guid.Empty))
                .When(x => x.StoreIds is not null)
                .WithMessage("StoreId must be unique per assignment.");
            assignment.RuleForEach(x => x.StoreIds).NotEmpty();
        });
    }
}
