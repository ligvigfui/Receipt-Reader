namespace RR.Data.DataBaseObjects;

[Tables(nameof(VendorAliasDBO))]
public class VendorAliasDBO
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    public string Name { get; set; }
    public string Address { get; set; }
    [StringLength(5)]
    public string Language { get; set; }
    public int VendorId { get; set; }
    public virtual VendorDBO Vendor { get; set; }
}
