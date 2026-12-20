namespace RR.Service.Services;

public class VendorService(IVendorRepository vendorRepository, IAddressService addressService) : IVendorService
{
    public Task<VendorDBO> GetOrCreateVendorWithAliasAsync(string name, string address, Vendor vendor, string language) =>
        vendorRepository.GetOrCreateVendorWithAliasAsync(name, address, vendor, language);

    public Task<List<VendorDBO>> GetVendorSuggestionsAsync(string query, int maxResults = 5) =>
        vendorRepository.GetVendorSuggestionsAsync(query, maxResults);

    public async Task<VendorDBO> CreateOrUpdateNoSave(Vendor vendor, VendorDBO? vendorDBO)
    {
        vendorDBO ??= await vendorRepository.GetVendorByIdAsync(vendor.Id ?? throw new ArgumentNullException("Vendor.Id must not be null"));
        ArgumentNullException.ThrowIfNull(vendorDBO);

        vendorDBO.HQ = vendor.VendorHQ is null ? null : await CreateOrUpdateHQNoSave(vendor.VendorHQ, vendorDBO.HQ);
        vendorDBO.Name = vendor.Name;
        vendorDBO.Address = vendor.Address is null ? null : await addressService.CreateOrUpdateNoSave(vendor.Address, vendorDBO.Address);

        return vendorDBO;
    }

    async Task<VendorHQDBO> CreateOrUpdateHQNoSave(VendorHQ vendorHQ, VendorHQDBO? vendorHQDBO)
    {
        ArgumentNullException.ThrowIfNull(vendorHQ);
        if (vendorHQ.Id is null && vendorHQDBO is null)
            return (VendorHQDBO)vendorHQ!;

        vendorHQDBO ??= await vendorRepository.GetVendorHQByIdAsync(vendorHQ.Id!.Value);
        ArgumentNullException.ThrowIfNull(vendorHQDBO);

        vendorHQDBO.Name = vendorHQ.Name;
        vendorHQDBO.Address = vendorHQ.Address is null ? null : await addressService.CreateOrUpdateNoSave(vendorHQ.Address, vendorHQDBO.Address);
        vendorHQDBO.TaxNumber = vendorHQ.TaxNumber;

        return vendorHQDBO;
    }
}
