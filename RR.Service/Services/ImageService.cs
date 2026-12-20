//using Azure.Storage.Blobs;
//using Azure.Storage.Blobs.Models;
//using Azure.Storage.Sas;

namespace RR.Service.Services;

public class ImageService(
    //BlobServiceClient blobServiceClient,
    IOptions<ImageSettings> imageSettings,
    IOptions<AzureBlobStorageSettings> azureBlobStorageSettings,
    IImageRepository imageRepository,
    ISecurityService securityService
) : IImageService
{
    async Task<(string path, int userShortId)> GetSavePathAsync(int? groupId, bool edit)
    {
        var user = await securityService.GetUserAsync();
        string savePath;
        if (groupId is not null)
        {
            var userGroup = await securityService.GetUserGroup(groupId.Value);
            if (edit && !userGroup.CanEditOwn)
                throw new UnauthorizedAccessException("Please request write access from a group administrator");
            if (!edit && !userGroup.CanRead)
                throw new UnauthorizedAccessException("Please request read access from a group administrator");
            savePath = Path.Combine(imageSettings.Value.Path, "Group", groupId.ToString()!);
        }
        else
            savePath = Path.Combine(imageSettings.Value.Path, "User", user.Id.ToString()!);
        if (!Directory.Exists(savePath))
            Directory.CreateDirectory(savePath);
        return (savePath, user.ShortId);
    }

    public async Task<ImageDBO> CreateImageAsync(
        IFormFile image,
        bool isPublic,
        int? groupId)
    {
        var (savePath, userShortId) = await GetSavePathAsync(groupId, true);

        var name = Guid.NewGuid().ToString() + Path.GetExtension(image.FileName);
        var filePath = Path.Combine(savePath, name);

        using var stream = new FileStream(filePath, FileMode.Create);
        await image.CopyToAsync(stream);

        return await imageRepository.CreateImageAsync(new ImageDBO
        {
            OriginalFileName = image.FileName,
            FileName = name,
            UserShortId = userShortId,
            GroupId = groupId,
            IsPublic = isPublic,
        });
    }

    public async Task<FileStream> GetImageAsync(int imageDBOId, int? groupId)
    {
        var (savePath, userShortId) = await GetSavePathAsync(groupId, false);

        var imageDBO = await imageRepository.GetImageByIdAsync(imageDBOId, userShortId, groupId);
        var filePath = Path.Combine(savePath, imageDBO?.FileName ?? throw new NotFoundException("The requested image does not exist."));
        if (!File.Exists(filePath))
            throw new NotFoundException("The requested image does not exist.");

        return new FileStream(filePath, FileMode.Open, FileAccess.Read);
    }

    public async Task<FileStream> GetImageAsync(string originalFileName, int? groupId)
    {
        var (savePath, userShortId) = await GetSavePathAsync(groupId, false);

        var imageDBO = await imageRepository.GetImageByFileNameAsync(originalFileName, userShortId, groupId);
        var filePath = Path.Combine(savePath, imageDBO?.FileName ?? throw new NotFoundException("The requested image does not exist."));
        if (!File.Exists(filePath))
            throw new NotFoundException("The requested image does not exist.");

        return new FileStream(filePath, FileMode.Open, FileAccess.Read);
    }

    //public async Task<AzureImageDBO> CreateAzureImageAsync(
    //    IFormFile image,
    //    bool isPublic,
    //    int? groupId)
    //{
    //    string containerName = isPublic ? azureBlobStorageSettings.Value.PublicContainerName : azureBlobStorageSettings.Value.PrivateContainerName;
    //    var accessType = isPublic ? PublicAccessType.Blob : PublicAccessType.None;

    //    // Get reference to the container
    //    var containerClient = blobServiceClient.GetBlobContainerClient(containerName);
    //    await containerClient.CreateIfNotExistsAsync(accessType);

    //    // Get reference to the blob
    //    var blobGuid = Guid.NewGuid().ToString();
    //    var blobClient = containerClient.GetBlobClient(blobGuid);

    //    using var memoryStream = new MemoryStream();
    //    await image.CopyToAsync(memoryStream);
    //    // Upload the image stream
    //    await blobClient.UploadAsync(memoryStream, new BlobHttpHeaders
    //    {
    //        ContentType = image.ContentType
    //    });

    //    // Create ImageBlobDBO to store blob URL and metadata
    //    var imageDBO = new AzureImageDBO
    //    {
    //        FileName = image.FileName,
    //        BlobGuid = blobGuid,
    //        ContentType = image.ContentType,
    //        IsPublic = isPublic,
    //        GroupId = groupId
    //        // Add other metadata as needed
    //    };
    //    return await imageRepository.CreateAzureImageAsync(imageDBO);
    //}

    //public async Task<Uri> GetImageURI(string fileName, int? groupId)
    //{
    //    var userId = (await securityService.GetUserAsync()).ShortId;
    //    if (groupId is not null)
    //    {
    //        var userGroup = await securityService.GetUserGroup(groupId.Value);
    //        if (userGroup.UserShortId != userId)
    //        {
    //            if (!userGroup.CanRead)
    //                throw new UnauthorizedAccessException("Please request read access from a group administrator");
    //            userId = userGroup.UserShortId;
    //        }
    //    }

    //    var blobGuid = await imageRepository.GetAzureImageBlobUrlAsync(fileName, userId, groupId) ??
    //        throw new NotFoundException("The requested image does not exist. Did you search in the correct group?");

    //    // Get reference to the private container
    //    var containerClient = blobServiceClient.GetBlobContainerClient(azureBlobStorageSettings.Value.PrivateContainerName);
    //    var blobClient = containerClient.GetBlobClient(blobGuid);

    //    // Check if the blob exists
    //    if (!await blobClient.ExistsAsync())
    //        throw new NotFoundException("The requested image does not exist.");
        
    //    // Download the blob content as a stream
    //    return blobClient.GenerateSasUri(BlobSasPermissions.Read, DateTimeOffset.UtcNow.AddMinutes(5));
    //}
}
