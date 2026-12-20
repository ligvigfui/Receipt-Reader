
namespace RR.Data.Interfaces;

public interface IImageRepository
{
    Task<AzureImageDBO> CreateAzureImageAsync(AzureImageDBO imageDBO);
    Task<ImageDBO> CreateImageAsync(ImageDBO imageDBO);
    Task<string?> GetAzureImageBlobUrlAsync(string fileName, int userShortId, int? groupId);
    Task<ImageDBO?> GetImageByFileNameAsync(string originalFileName, int userShortId, int? groupId);
    Task<ImageDBO?> GetImageByIdAsync(int imageDBOId, int userShortId, int? groupId);
}
