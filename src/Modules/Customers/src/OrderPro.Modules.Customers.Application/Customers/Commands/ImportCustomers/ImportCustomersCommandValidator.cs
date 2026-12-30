using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.ImportCustomers;

internal sealed class ImportCustomersCommandValidator : AbstractValidator<ImportCustomersCommand>
{
    public const int MaxItems = 5000;

    public ImportCustomersCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(items => items.Count <= MaxItems);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.Id).NotEmpty();
            item.RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(IdempotencyKey.MaxLength);
            item.RuleFor(x => x.Action)
                .Must(action => action is ImportCustomerActions.Upsert
                    or ImportCustomerActions.Update
                    or ImportCustomerActions.Archive);

            item.When(
                x => x.Action is ImportCustomerActions.Upsert or ImportCustomerActions.Update
                    && !x.IsDeleted,
                () =>
                {
                    item.RuleFor(x => x.Name).NotEmpty().MaximumLength(300);
                    item.RuleFor(x => x.Code).NotEmpty().MaximumLength(50);
                    item.RuleFor(x => x.FirstName).MaximumLength(150);
                    item.RuleFor(x => x.LastName).MaximumLength(150);
                    item.RuleFor(x => x.NationalCode).MaximumLength(20);
                    item.RuleFor(x => x.EconomicCode).MaximumLength(50);
                    item.RuleFor(x => x.RegistrationNumber).MaximumLength(100);
                    item.RuleFor(x => x.Phone).MaximumLength(50);
                    item.RuleFor(x => x.PostalCode).MaximumLength(20);
                    item.RuleFor(x => x.OutSourceID).MaximumLength(100);
                    item.RuleFor(x => x.OutSourceStatusID).MaximumLength(100);
                    item.RuleFor(x => x.CreditLimit).GreaterThanOrEqualTo(0);
                    item.RuleFor(x => x.DeleteReason).MaximumLength(500);
                });
        });
    }
}
