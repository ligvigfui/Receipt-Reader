namespace RR.Data.DataBaseObjects;

public class ImageDBO : AbstractPublicOwnable
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }
    public string OriginalFileName { get; set; }
    public string FileName { get; set; }
}
