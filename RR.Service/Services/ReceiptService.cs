namespace RR.Service.Services;

public class ReceiptService(
    IProductService productService,
    IReceiptRepository receiptRepository,
    ISecurityService securityService,
    IVendorService vendorService,
    IImageService imageService,
    IImageRepository imageRepository,
    IValidator<Receipt> validator
) : IReceiptService
{
    public async Task<Receipt?> GetReceiptByImageOriginalNameAsync(string originalFileName, CancellationToken cancellationToken)
    {
        var user = await securityService.GetUserAsync();
        var imageDBO = await imageRepository.GetImageByFileNameAsync(originalFileName, user.ShortId, null);
        if (imageDBO is null)
            return null;
        return await receiptRepository.GetReceiptByImageIdAsync(imageDBO.Id, cancellationToken);
    }

    public async Task<Receipt> CreateReceiptAsync(Receipt receipt, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(receipt, cancellationToken);
        if (receipt.Id.HasValue || receipt.GroupId.HasValue || receipt.Items.Any(item => item.Id.HasValue))
            throw new BadRequestException("A new receipt cannot specify receipt, group, or item IDs.");
        return await PersistReceiptAsync(receipt, null, cancellationToken);
    }

    public async Task<Receipt> CreateReceiptFromAnalysisAsync(ReceiptAnalysis analysis, IFormFile image, CancellationToken cancellationToken = default)
    {
        var imageDBO = await imageService.CreateImageAsync(image, false, null);
        analysis.Receipt.ImageId = imageDBO.Id;
        var result = await validator.ValidateAsync(analysis.Receipt, cancellationToken);
        analysis.Receipt.AnalysisWarnings = [.. result.Errors.Select(error => error.ErrorMessage)];
        return await PersistReceiptAsync(analysis.Receipt, analysis.OriginalResponse, cancellationToken);
    }

    private async Task<Receipt> PersistReceiptAsync(Receipt receipt, string? originalResponse, CancellationToken cancellationToken)
    {
        var user = await securityService.GetUserAsync();
        var items = new List<ReceiptItemDBO>();
        foreach (var item in receipt.Items)
        {
            var product = await productService.GetOrCreateProductWithAliasAsync(item, "hu-HU", user, null);
            items.Add(new ReceiptItemDBO
            {
                Product = product,
                OriginalRecognizedName = originalResponse is null ? item.OriginalRecognizedName : item.OriginalRecognizedName ?? item.Name,
                Quantity = item.Quantity,
                Measurement = item.Measurement,
                PricePerQuantity = item.PricePerQuantity,
            });
        }
        var receiptDBO = new ReceiptDBO
        {
            UserShortId = user.ShortId,
            Vendor = await vendorService.GetOrCreateVendorWithAliasAsync(receipt.Vendor.Name, receipt.Vendor.Address.StreetAddress, receipt.Vendor, "hu-HU"),
            TransactionDateTime = receipt.TransactionDateTime,
            OriginalAnalysisResponse = originalResponse,
            Items = items,
            ImageId = receipt.ImageId,
        };
        var savedReceipt = await receiptRepository.CreateReceipt(receiptDBO, cancellationToken);
        receipt.Id = savedReceipt.Id;
        for (var index = 0; index < receipt.Items.Count; index++)
        {
            receipt.Items[index].Id = savedReceipt.Items[index].Id;
            receipt.Items[index].OriginalRecognizedName = savedReceipt.Items[index].OriginalRecognizedName;
        }
        return receipt;
    }

    public async Task<Receipt> UpdateReceiptAsync(int id, Receipt receipt, CancellationToken cancellationToken = default)
    {
        if (id <= 0 || (receipt.Id.HasValue && receipt.Id != id))
            throw new BadRequestException("Receipt ID does not match the request.");
        await validator.ValidateAndThrowAsync(receipt, cancellationToken);

        var user = await securityService.GetUserAsync();
        var saved = await receiptRepository.GetDetailedReceiptByIdAsync(id, user.ShortId, cancellationToken) ??
            throw new NotFoundException("The receipt does not exist.");

        saved.Vendor = await vendorService.CreateOrUpdateNoSave(receipt.Vendor, saved.Vendor);

        var existingItems = saved.Items.ToDictionary(item => item.Id);
        var requestedIds = receipt.Items.Where(item => item.Id.HasValue).Select(item => item.Id!.Value).ToList();
        if (requestedIds.Distinct().Count() != requestedIds.Count || requestedIds.Any(itemId => !existingItems.ContainsKey(itemId)))
            throw new BadRequestException("Receipt contains duplicate or unknown item IDs. Please refresh your page.");

        saved.TransactionDateTime = receipt.TransactionDateTime;
        var removedItems = saved.Items.Where(item => !requestedIds.Contains(item.Id)).ToList();
        receiptRepository.RemoveItemsNoSave(removedItems);
        foreach (var removed in removedItems)
            saved.Items.Remove(removed);
        var updatedItems = new List<ReceiptItemDBO>();
        foreach (var item in receipt.Items)
        {
            ReceiptItemDBO entity;
            if (item.Id is int itemId)
            {
                entity = existingItems[itemId];
                if (entity.Product.Name != item.Name)
                    entity.Product = await productService.GetOrCreateProductWithAliasAsync(item, "hu-HU", user, null);
            }
            else
            {
                entity = new ReceiptItemDBO { Product = await productService.GetOrCreateProductWithAliasAsync(item, "hu-HU", user, null) };
                saved.Items.Add(entity);
            }
            entity.OriginalRecognizedName = item.OriginalRecognizedName;
            entity.Quantity = item.Quantity;
            entity.Measurement = item.Measurement;
            entity.PricePerQuantity = item.PricePerQuantity;
            updatedItems.Add(entity);
        }
        await receiptRepository.SaveAsync(cancellationToken);
        return saved;
    }

    public async Task DeleteReceiptAsync(int id, CancellationToken cancellationToken = default)
    {
        if (id <= 0)
            throw new BadRequestException("Receipt ID must be positive.");
        var user = await securityService.GetUserAsync();
        var saved = await receiptRepository.GetDetailedReceiptByIdAsync(id, user.ShortId, cancellationToken) ??
            throw new NotFoundException("The receipt does not exist.");
        receiptRepository.RemoveItemsNoSave(saved.Items);
        await receiptRepository.RemoveReceipt(saved, cancellationToken);
    }

    public async Task<ReceiptPage> GetReceiptsAsync(int? beforeId, CancellationToken cancellationToken = default)
    {
        if (beforeId <= 0)
            throw new BadRequestException("The receipt cursor must be positive.");
        const int pageSize = 10;
        var user = await securityService.GetUserAsync();
        var records = await receiptRepository.GetReceiptsAsync(user.ShortId, beforeId, pageSize + 1, cancellationToken);
        var page = records.Take(pageSize).ToList();
        return new ReceiptPage
        {
            Receipts = page.Select(record => (Receipt)record).ToList(),
            NextCursor = records.Count > pageSize ? page[^1].Id : null
        };
    }
}
