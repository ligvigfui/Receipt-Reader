

namespace RR.Service.Interfaces;

public interface IImageService
{
    //Task<AzureImageDBO> CreateAzureImageAsync(IFormFile image, bool isPublic, int? groupId);
    Task<ImageDBO> CreateImageAsync(IFormFile image, bool isPublic, int? groupId);
    Task<FileStream> GetImageAsync(string originalFileName, int? groupId);
    Task<FileStream> GetImageAsync(int imageDBOId, int? groupId);
    //Task<Uri> GetImageURI(string fileName, int? groupId);
}
