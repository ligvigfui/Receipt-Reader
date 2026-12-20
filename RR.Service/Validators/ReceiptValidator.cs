namespace RR.Service.Validators;

public class ReceiptValidator : AbstractValidator<Receipt>
{
    public ReceiptValidator(IReceiptRepository receiptRepository, ISecurityService securityService)
    {
        RuleFor(r => r.Vendor).SetValidator(new VendorValidator());
        RuleForEach(r => r.Items).SetValidator(new ItemValidator());
        RuleFor(r => r)
            .CustomAsync(async (receipt, context, cancellation) =>
            {
                var user = await securityService.GetUserAsync();

                var similarReceipts = await receiptRepository.GetSimilarReceiptsAsync(receipt, user.ShortId, 5, cancellation);

                if (similarReceipts.Count > 0)
                {
                    context.AddFailure(
                        $"A similar receipt already exists. Matched Ids: {string.Join(", ", similarReceipts.Select(r => r.Id))}");
                }
            });
    }
}
