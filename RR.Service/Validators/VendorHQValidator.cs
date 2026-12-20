namespace RR.Service.Validators;

public class VendorHQValidator : AbstractValidator<VendorHQ>
{
    public VendorHQValidator()
    {
        RuleFor(v => v.Name).NotEmpty().WithMessage("Vendor HQ name is required.");
        RuleFor(v => v.Address).SetValidator(new AddressValidator()).When(v => v.Address is not null);
    }
}
