using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;

internal sealed class DeleteProvinceCommandValidator : AbstractValidator<DeleteProvinceCommand>
{
    public DeleteProvinceCommandValidator()
    {
        RuleFor(x => x.ProvinceId)
            .GreaterThan(0).WithMessage("ProvinceId must be greater than 0.");
    }
}