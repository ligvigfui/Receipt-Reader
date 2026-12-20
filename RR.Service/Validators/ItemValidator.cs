namespace RR.Service.Validators;

public class ItemValidator : AbstractValidator<ReceiptItem>
{
    public ItemValidator()
    {
        RuleFor(i => i.Name).NotEmpty().WithMessage("Item name is required.");
        RuleFor(i => i.Quantity).GreaterThan(0).WithMessage("Item quantity must be greater than zero.");
    }
}
