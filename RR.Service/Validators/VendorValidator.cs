namespace RR.Service.Validators;

public class VendorValidator : AbstractValidator<Vendor>
{
    public VendorValidator()
    {
        RuleFor(v => v.Name).NotEmpty().WithMessage("Vendor name is required.");
        RuleFor(v => v.Address).SetValidator(new AddressValidator()).When(v => v.Address is not null);
        RuleFor(v => v.VendorHQ).SetValidator(new VendorHQValidator()).When(v => v.VendorHQ is not null);
    }
}
