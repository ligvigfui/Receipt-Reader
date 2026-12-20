namespace RR.API.Controllers;

[ApiController]
[Route("[controller]")]
public class VendorController(
    //ILogger<VendorController> logger,
    IVendorRepository vendorRepository
) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAsync([FromQuery][Required] int id) =>
        Ok(await vendorRepository.GetVendorByIdAsync(id));

    [HttpGet("suggestions")]
    public async Task<IActionResult> GetSuggestionsAsync([FromQuery][Required] string query, [FromQuery] int maxResults = 5) =>
        Ok((await vendorRepository.GetVendorSuggestionsAsync(query, maxResults)).Select(vendorDTO => (Vendor)vendorDTO));
}
