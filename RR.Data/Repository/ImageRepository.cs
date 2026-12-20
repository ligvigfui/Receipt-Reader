namespace RR.Data.Repository;

public class ImageRepository (
    ApplicationDbContext context
) : IImageRepository
{
    public async Task<ImageDBO> CreateImageAsync(ImageDBO imageDBO)
    {
        await context.Images.AddAsync(imageDBO);
        await context.SaveChangesAsync();
        return imageDBO;
    }

    public async Task<ImageDBO?> GetImageByFileNameAsync(string originalFileName, int userShortId, int? groupId) =>
        await context.Images
            .Where(i => i.OriginalFileName == originalFileName && i.UserShortId == userShortId && i.GroupId == groupId)
            .FirstOrDefaultAsync();

    public async Task<ImageDBO?> GetImageByIdAsync(int imageDBOId, int userShortId, int? groupId) =>
        await context.Images
            .Where(i => i.Id == imageDBOId && i.UserShortId == userShortId && i.GroupId == groupId)
            .FirstOrDefaultAsync();

    public async Task<AzureImageDBO> CreateAzureImageAsync(AzureImageDBO imageDBO)
    {
        await context.AzureImages.AddAsync(imageDBO);
        await context.SaveChangesAsync();
        return imageDBO;
    }
    public async Task<string?> GetAzureImageBlobUrlAsync(string fileName, int userShortId, int? groupId)
    {
        return await context.AzureImages
            .Where(i => i.FileName == fileName && i.UserShortId == userShortId && i.GroupId == groupId)
            .Select(i => i.BlobGuid)
            .FirstOrDefaultAsync();
    }
}