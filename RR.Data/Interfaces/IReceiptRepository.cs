namespace RR.Data.Interfaces;

public interface IReceiptRepository
{
    Task<ReceiptDBO> CreateReceipt(ReceiptDBO receiptDBO, CancellationToken cancellationToken = default);
    Task<ReceiptDBO?> GetDetailedReceiptByIdAsync(int id, int userShortId, CancellationToken cancellationToken = default);
    Task<ReceiptDBO?> GetReceiptByImageIdAsync(int imageId, CancellationToken cancellationToken = default);
    Task<List<ReceiptDBO>> GetReceiptsAsync(int userShortId, int? beforeId, int limit, CancellationToken cancellationToken = default);
    Task<List<ReceiptDBO>> GetSimilarReceiptsAsync(Receipt receipt, int userShortId, int limit = 5, CancellationToken cancellationToken = default);
    void RemoveItemsNoSave(IEnumerable<ReceiptItemDBO> items);
    Task RemoveReceipt(ReceiptDBO receipt, CancellationToken cancellationToken = default);
    Task SaveAsync(CancellationToken cancellationToken = default);
}
