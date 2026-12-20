namespace RR.Data.Interfaces;

public interface IVendorRepository
{
    Task<VendorDBO> CreateVendorAsync(VendorDBO vendor);
    Task<VendorDBO> GetOrCreateVendorWithAliasAsync(string name, string address, Vendor vendor, string language);
    public Task<VendorDBO?> GetVendorByIdAsync(int vendorId);
    Task<VendorHQDBO?> GetVendorHQByIdAsync(int vendorHQId);
    Task<VendorDBO?> GetVendorWithAliasAsync(string name, string address, string language);
    Task<List<VendorDBO>> GetVendorSuggestionsAsync(string query, int maxResults = 5);
}
