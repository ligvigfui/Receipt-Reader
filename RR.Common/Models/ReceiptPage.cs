namespace RR.Common.Models;

public class ReceiptPage
{
    public required List<Receipt> Receipts { get; set; }
    public int? NextCursor { get; set; }
}
