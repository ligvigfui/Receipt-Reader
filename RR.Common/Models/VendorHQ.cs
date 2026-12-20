namespace RR.Common.Models;

public class VendorHQ
{
    public int? Id { get; set; }
    public required string Name { get; set; }
    public Address? Address { get; set; }
    public string? TaxNumber { get; set; }
}
