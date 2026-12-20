namespace RR.API.Controllers;

[ApiController]
[Route("[controller]")]
[AuthorizeRoles(Role.User)]
public class AddressController(
    //ILogger<AddressController> logger,
    IAddressService addressService
) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery][Required] int id) =>
        Ok(await addressService.GetAddressByIdAsync(id));

    [HttpPost]
    [Route(nameof(Create))]
    public async Task<IActionResult> Create([FromBody] Address address) =>
        CreatedAtAction(nameof(Create), await addressService.CreateAddressAsync(address));


}
