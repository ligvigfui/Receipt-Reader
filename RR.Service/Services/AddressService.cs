namespace RR.Service.Services;

public class AddressService(IAddressRepository addressRepository) : IAddressService
{
    public async Task<Address> CreateAddressAsync(AddressDBO address) =>
        await addressRepository.CreateAddressAsync(address);

    public async Task<Address?> GetAddressByIdAsync(int addressId) =>
        await addressRepository.GetAddressByIdAsync(addressId);

    public async Task<AddressDBO> CreateOrUpdateNoSave(Address address, AddressDBO? addressDBO)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.Id is null && addressDBO is null)
            return (AddressDBO)address!;

        addressDBO ??= await addressRepository.GetAddressByIdAsync(address.Id!.Value);
        ArgumentNullException.ThrowIfNull(addressDBO);

        addressDBO.Country = address.Country;
        addressDBO.Region = address.Region;
        addressDBO.PostalCode = address.PostalCode;
        addressDBO.City = address.City;
        addressDBO.StreetAddress = address.StreetAddress;
        addressDBO.Note = address.Note;

        return addressDBO;
    }
}
