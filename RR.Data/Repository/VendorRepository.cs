namespace RR.Data.Repository;

public class VendorRepository(
    IAddressRepository addressRepository,
    ApplicationDbContext context
) : IVendorRepository
{
    public async Task<List<VendorDBO>> GetVendorSuggestionsAsync(string query, int maxResults = 5) =>
        await context.Vendors
            .Include(vendor => vendor.Address)
            .Include(vendor => vendor.HQ).ThenInclude(hq => hq.Address)
            .OrderBy(vendor => ApplicationDbContext.Levenshtein(vendor.Name + vendor.HQ.Name, query))
            .Take(maxResults)
            .ToListAsync();

    public async Task<VendorDBO?> GetVendorByIdAsync(int vendorId) =>
        await context.Vendors.FirstOrDefaultAsync(vendor => vendor.Id == vendorId);

    public async Task<VendorHQDBO?> GetVendorHQByIdAsync(int vendorHQId) =>
        await context.VendorHQs.FirstOrDefaultAsync(vendorHQ => vendorHQ.Id == vendorHQId);

    public async Task<VendorDBO> CreateVendorAsync(VendorDBO vendor)
    {
        await context.Vendors.AddAsync(vendor);
        await context.SaveChangesAsync();
        return vendor;
    }

    public async Task<VendorDBO> GetOrCreateVendorWithAliasAsync(string name, string address, Vendor vendor, string language)
    {
        language = language ?? throw new BadRequestException("Language must be specified either in receipt or user profile.");
        var existingVendor = await GetVendorWithAliasAsync(name, address, language);
        if (existingVendor != null)
            return existingVendor;
        var vendorDBO = (VendorDBO)vendor;
        vendorDBO.Aliases.Add(new VendorAliasDBO
        {
            Name = name,
            Address = address,
            Language = language
        });
        vendorDBO.Address = vendor.Address is null ? null : await addressRepository.GetOrCreateAddressAsync(vendor.Address);
        var vendorHQDBO = vendor.VendorHQ is null ? null : await context.VendorHQs.FirstOrDefaultAsync(hq => hq.Id == vendor.VendorHQ.Id || (hq.TaxNumber == vendor.VendorHQ.TaxNumber));
        vendorDBO.HQ = vendorHQDBO ?? (vendor.VendorHQ is null ? null : new VendorHQDBO
        {
            Name = vendor.VendorHQ.Name,
            TaxNumber = vendor.VendorHQ.TaxNumber,
            Address = vendor.VendorHQ.Address is null ? null : await addressRepository.GetOrCreateAddressAsync(vendor.VendorHQ.Address)
        });

        return await CreateVendorAsync(vendorDBO);
    }

    public async Task<VendorDBO?> GetVendorWithAliasAsync(string name, string address, string language)
    {
        var alias = await context.VendorAliases
            .Where(alias =>
                alias.Name == name &&
                alias.Address == address &&
                alias.Language == language)
            .Include(x => x.Vendor)
            .ThenInclude(x => x.HQ)
            .FirstOrDefaultAsync();
        if (alias?.Vendor != null)
            return alias.Vendor;
        var vendor = await context.Vendors.Include(x => x.HQ).ThenInclude(x => x.Address)
                            .FirstOrDefaultAsync(vendor => vendor.Name == name && vendor.Address.StreetAddress == address);
        return vendor;
    }
}
