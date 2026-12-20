namespace RR.Data.Repository;

public class AddressRepository(ApplicationDbContext context) : IAddressRepository
{
    public async Task<AddressDBO> CreateAddressAsync(AddressDBO address)
    {
        await context.Addresses.AddAsync(address);
        await context.SaveChangesAsync();
        return address;
    }

    public async Task<AddressDBO?> GetAddressByIdAsync(int? addressId) =>
        addressId == null ? null : await context.Addresses.FirstOrDefaultAsync(address => address.Id == addressId);

    public async Task<AddressDBO> GetOrCreateAddressAsync(Address address)
    {
        var addressDBO = await context.Addresses.FirstOrDefaultAsync(a =>
            a.Id == address.Id || (
            a.Country == address.Country &&
            a.PostalCode == address.PostalCode &&
            a.City == address.City &&
            a.StreetAddress == address.StreetAddress
        ));
        if (addressDBO != null)
            return addressDBO;
        return await CreateAddressAsync(address!);
    }
}
