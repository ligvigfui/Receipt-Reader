namespace RR.Service.Interfaces;

public interface IReceiptService
{
    Task<Receipt> CreateReceiptAsync(Receipt receipt, CancellationToken cancellationToken);
    Task<Receipt> CreateReceiptFromAnalysisAsync(ReceiptAnalysis analysis, IFormFile image, CancellationToken cancellationToken = default);
    Task<Receipt> UpdateReceiptAsync(int id, Receipt receipt, CancellationToken cancellationToken = default);
    Task DeleteReceiptAsync(int id, CancellationToken cancellationToken = default);
    Task<ReceiptPage> GetReceiptsAsync(int? beforeId, CancellationToken cancellationToken = default);
    Task<Receipt?> GetReceiptByImageOriginalNameAsync(string originalFileName, CancellationToken cancellationToken);
}
