namespace RR.API.Controllers;

[ApiController]
[Authorize]
[Route("[controller]")]
public class ReceiptController(
    IReceiptService receiptService,
    IReceiptAnalysisService receiptAnalysisService,
    ISecurityService securityService
) : ControllerBase
{
    [HttpPost("Analyze")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<Receipt>(StatusCodes.Status201Created)]
    [RequestSizeLimit(10 * 1024 * 1024 + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10 * 1024 * 1024)]
    public async Task<IActionResult> Analyze(
        [Required] IFormFile image,
        CancellationToken cancellationToken)
    {
        await securityService.GetUserAsync();
        var receipt = await receiptAnalysisService.AnalyzeImageAsync(image, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, receipt);
    }

    [HttpPost("Create")]
    public async Task<IActionResult> PostAsync(
        [FromBody][Required] Receipt receipt, CancellationToken cancellationToken)
    {
        var newReceipt = await receiptService.CreateReceiptAsync(receipt, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, newReceipt);
    }

    [HttpPost]
    [ProducesResponseType<Receipt>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody][Required] Receipt receipt, CancellationToken cancellationToken)
    {
        var created = await receiptService.CreateReceiptAsync(receipt, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<Receipt>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        int id, [FromBody][Required] Receipt receipt, CancellationToken cancellationToken)
    {
        var updated = await receiptService.UpdateReceiptAsync(id, receipt, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await receiptService.DeleteReceiptAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet]
    [ProducesResponseType<ReceiptPage>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get([FromQuery] int? beforeId, CancellationToken cancellationToken) =>
        Ok(await receiptService.GetReceiptsAsync(beforeId, cancellationToken));
}
