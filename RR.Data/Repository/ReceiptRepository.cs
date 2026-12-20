namespace RR.Data.Repository;

public class ReceiptRepository(
    ApplicationDbContext context
) : IReceiptRepository
{
    public Task<List<ReceiptDBO>> GetSimilarReceiptsAsync(Receipt receipt, int userShortId, int limit = 5, CancellationToken cancellationToken = default) =>
        context.Receipts
            .Include(r => r.Vendor)
            .Include(r => r.Items)
            .Where(r =>
                r.UserShortId == userShortId &&
                r.GroupId == receipt.GroupId &&
                r.TransactionDateTime == receipt.TransactionDateTime &&
                r.Items.Sum(i => i.Quantity * i.PricePerQuantity) == receipt.Total &&
                r.Vendor.Id == receipt.Vendor.Id &&
                r.Items.Count == receipt.Items.Count)
            .AsNoTracking()
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<ReceiptDBO?> GetReceiptByImageIdAsync(int imageId, CancellationToken cancellationToken = default) =>
        ReceiptsWithDetails().FirstOrDefaultAsync(r => r.ImageId == imageId, cancellationToken);

    public async Task<ReceiptDBO> CreateReceipt(ReceiptDBO receiptDBO, CancellationToken cancellationToken = default)
    {
        await context.AddAsync(receiptDBO, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return receiptDBO;
    }

    private IQueryable<ReceiptDBO> ReceiptsWithDetails() =>
        context.Receipts
            .Include(r => r.Vendor).ThenInclude(v => v.Address)
            .Include(r => r.Vendor).ThenInclude(v => v.HQ).ThenInclude(h => h.Address)
            .Include(r => r.Items).ThenInclude(i => i.Product);

    public Task<ReceiptDBO?> GetDetailedReceiptByIdAsync(int id, int userShortId, CancellationToken cancellationToken = default) =>
        ReceiptsWithDetails().FirstOrDefaultAsync(r => r.Id == id && r.UserShortId == userShortId, cancellationToken);

    public Task<List<ReceiptDBO>> GetReceiptsAsync(int userShortId, int? beforeId, int limit, CancellationToken cancellationToken = default) =>
        ReceiptsWithDetails().AsNoTracking()
            .Where(r => r.UserShortId == userShortId && (!beforeId.HasValue || r.Id < beforeId.Value))
            .OrderByDescending(r => r.Id).Take(limit).ToListAsync(cancellationToken);

    public void RemoveItemsNoSave(IEnumerable<ReceiptItemDBO> items) => context.ReceiptItems.RemoveRange(items);

    public async Task RemoveReceipt(ReceiptDBO receipt, CancellationToken cancellationToken = default)
    {
        context.Receipts.Remove(receipt);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default) =>
        await context.SaveChangesAsync(cancellationToken);
}
