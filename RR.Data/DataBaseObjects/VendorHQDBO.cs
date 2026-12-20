namespace RR.Data.DataBaseObjects;

[Tables(nameof(VendorHQDBO))]
public class VendorHQDBO
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    public virtual List<VendorDBO> Vendors { get; set; } = [];
    public string Name { get; set; }
    public int? AddressId { get; set; }
    public virtual AddressDBO? Address { get; set; }
    public string? TaxNumber { get; set; }

    public static implicit operator VendorHQDBO?(VendorHQ? vendorHQ) => vendorHQ is null ? null : new()
    {
        Name = vendorHQ.Name,
        Address = vendorHQ.Address,
        TaxNumber = vendorHQ.TaxNumber,
    };

    public static implicit operator VendorHQ(VendorHQDBO vendorHQDBO) => new()
    {
        Id = vendorHQDBO.Id,
        Name = vendorHQDBO.Name,
        Address = vendorHQDBO.Address is null ? null : (Address)vendorHQDBO.Address,
        TaxNumber = vendorHQDBO.TaxNumber
    };
}
