namespace RR.Service.Interfaces;

public interface IReceiptAnalysisService
{
    Task<Receipt> AnalyzeImageAsync(IFormFile image, CancellationToken cancellationToken = default);
}
