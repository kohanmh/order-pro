using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;

internal sealed class UpdateProvinceCommandValidator : AbstractValidator<UpdateProvinceCommand>
{
    public UpdateProvinceCommandValidator()
    {
        RuleFor(x => x.ProvinceId)
            .GreaterThan(0).WithMessage("Id must be greater than 0.");

        RuleFor(x => x.CountryId)
            .GreaterThan(0).WithMessage("CountryId must be greater than 0.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Province name is required.")
            .MaximumLength(200).WithMessage("Province name must be at most 200 characters.");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Province code is required.")
            .MaximumLength(50).WithMessage("Province code must be at most 50 characters.");
    }
}