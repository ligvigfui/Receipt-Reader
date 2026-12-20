namespace RR.Service.Interfaces;

public interface IDocumentIntelligenceService
{
    Task<string> ExtractReceiptDataFromImageAsync(byte[] imageBytes);
    Task<ReceiptAnalysis> AnalyzeReceiptAsync(Stream image, CancellationToken cancellationToken = default);
}
