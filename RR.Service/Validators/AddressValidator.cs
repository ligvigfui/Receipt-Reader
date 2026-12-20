namespace RR.Service.Validators;

public class AddressValidator : AbstractValidator<Address>
{
    public AddressValidator()
    {
        RuleFor(a => a.City).NotEmpty().WithMessage("City is required.");
        RuleFor(a => a.StreetAddress).NotEmpty().WithMessage("Street address is required.");
    }
}
