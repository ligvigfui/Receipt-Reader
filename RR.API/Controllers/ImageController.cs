namespace RR.API.Controllers;

[ApiController]
[Route("[controller]")]
public class ImageController(
    IImageService imageService,
    ISecurityService securityService
) : ControllerBase
{
    [HttpPost("Upload/{isPublic}")]
    public async Task<IActionResult> UploadImage(
        bool isPublic,
        int? groupId,
        IFormFile file
    )
    {
        var imageDBO = await imageService.CreateImageAsync(file, isPublic, groupId);
        return CreatedAtAction(nameof(UploadImage), imageDBO);
    }

    [HttpGet("{imageDBOId}")]
    public async Task<IActionResult> GetImage(int imageDBOId, int? groupId)
    {
        var imageStream = await imageService.GetImageAsync(imageDBOId, groupId);
        return File(imageStream, "application/octet-stream");
    }
}
