namespace RR.Service.Interfaces;

public interface IVendorService
{
    Task<VendorDBO> GetOrCreateVendorWithAliasAsync(string name, string address, Vendor vendor, string language);
    Task<List<VendorDBO>> GetVendorSuggestionsAsync(string query, int maxResults = 5);
    Task<VendorDBO> CreateOrUpdateNoSave(Vendor vendor, VendorDBO? vendorDBO);
}
