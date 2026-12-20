import { Address } from './Address';
import { VendorHQ } from './VendorHQ';

export class Vendor {
  id: number | null;
  name: string;
  address: Address;
  vendorHQ: VendorHQ;

  constructor() {
    this.id = null;
    this.name = '';
    this.address = new Address();
    this.vendorHQ = new VendorHQ();
  }

    static from(obj: any): Vendor {
    const v = Object.assign(new Vendor(), obj);
    v.address = obj.address ? Address.from(obj.address) : new Address();
    v.vendorHQ = obj.vendorHQ ? VendorHQ.from(obj.vendorHQ) : new VendorHQ();
    return v;
  }

  isEmpty(): boolean {
    return (!this.name || this.name.trim() === '') &&
      this.address.isEmpty() &&
      this.vendorHQ.isEmpty();
  }

  toJSON() {
    const address = (value: Address) => value.id == null && value.isEmpty() ? null : {
      ...value,
      country: value.country || null,
      region: value.region || null,
      postalCode: value.postalCode || null,
      city: value.city ?? '',
      streetAddress: value.streetAddress ?? '',
      note: value.note || null
    };
    const hq = this.vendorHQ;
    return {
      id: this.id,
      name: this.name,
      address: address(this.address),
      vendorHQ: hq.id == null && hq.isEmpty() ? null : {
        ...hq,
        taxNumber: hq.taxNumber || null,
        address: address(hq.address)
      }
    };
  }
}
