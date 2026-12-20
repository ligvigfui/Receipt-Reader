namespace RR.Service.Interfaces;

public interface IAddressService
{
    Task<Address> CreateAddressAsync(AddressDBO address);
    Task<Address?> GetAddressByIdAsync(int addressId);
    Task<AddressDBO> CreateOrUpdateNoSave(Address address, AddressDBO? addressDBO);
}
