using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;

internal sealed class ImportCustomersCommandValidator : AbstractValidator<ImportCustomersCommand>
{
    public const int MaxItems = 500;

    public ImportCustomersCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(160);
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportCustomerActions.Upsert
                    or ImportCustomerActions.Update
                    or ImportCustomerActions.Archive);
        });
    }
}
