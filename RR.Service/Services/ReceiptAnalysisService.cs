namespace RR.Service.Services;

public class ReceiptAnalysisService(
    IDocumentIntelligenceService documentIntelligenceService,
    IReceiptService receiptService
) : IReceiptAnalysisService
{
    public const int MaximumImageBytes = 10 * 1024 * 1024;

    public async Task<Receipt> AnalyzeImageAsync(IFormFile image, CancellationToken cancellationToken = default)
    {
        if (image.Length == 0)
            throw new BadRequestException("No image uploaded.");
        if (image.Length > MaximumImageBytes)
            throw new BadRequestException("The image must not exceed 10 MiB.");
        if (image.ContentType is not ("image/jpeg" or "image/png"))
            throw new BadRequestException("Only JPEG and PNG images are supported.");

        var existingReceipt = await receiptService.GetReceiptByImageOriginalNameAsync(image.FileName, cancellationToken);
        if (existingReceipt != null)
            throw new BadRequestException("An image with the same name has already been uploaded. Please don't upload the same image multiple times.");

        using var stream = new MemoryStream();
        await image.CopyToAsync(stream, cancellationToken);
        var bytes = stream.GetBuffer().AsSpan(0, (int)stream.Length);
        var isJpeg = bytes.StartsWith(new byte[] { 0xff, 0xd8, 0xff });
        var isPng = bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a });
        if (stream.Length == 0 || stream.Length > MaximumImageBytes ||
            !(image.ContentType == "image/jpeg" ? isJpeg : isPng))
            throw new BadRequestException("The uploaded file is not a valid JPEG or PNG image.");

        stream.Position = 0;
        var analysis = await documentIntelligenceService.AnalyzeReceiptAsync(stream, cancellationToken);
        return await receiptService.CreateReceiptFromAnalysisAsync(analysis, image, cancellationToken);
    }
}
