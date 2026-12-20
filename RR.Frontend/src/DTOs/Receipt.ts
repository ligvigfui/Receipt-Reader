import { Vendor } from './Vendor';
import { ReceiptItem } from './ReceiptItem';

export class Receipt {
  id: number | null = null;
  groupId: number | null = null;
  language: string | null = null;
  vendor = new Vendor();
  items = [new ReceiptItem()];
  transactionDateTime: string | null = null;
  analysisWarnings: string[] = [];
  imageId: string | null = null;

  get total(): number {
    return this.items.reduce((sum, item) => sum + item.price, 0);
  }

  static from(obj: Receipt): Receipt {
    if (!obj || typeof obj !== 'object' || obj.id == null || !Number.isInteger(obj.id) || obj.id <= 0 ||
        !obj.vendor || typeof obj.vendor.name !== 'string' ||
        !Array.isArray(obj.items) || !Array.isArray(obj.analysisWarnings) ||
        !obj.analysisWarnings.every(warning => typeof warning === 'string') ||
        (obj.transactionDateTime != null && typeof obj.transactionDateTime !== 'string') ||
        !obj.items.every(item => item && typeof item.name === 'string' &&
          typeof item.quantity === 'number' && Number.isFinite(item.quantity) &&
          typeof item.pricePerQuantity === 'number' && Number.isFinite(item.pricePerQuantity) &&
          ['grams', 'kilograms', 'liters', 'mililiters', 'pieces'].includes(item.measurement))) {
      throw new Error('The server returned an invalid receipt.');
    }
    const receipt = new Receipt();
    receipt.id = obj.id;
    receipt.groupId = obj.groupId ?? null;
    receipt.language = obj.language ?? null;
    receipt.vendor = Vendor.from(obj.vendor);
    receipt.items = obj.items.map(ReceiptItem.from);
    receipt.transactionDateTime = obj.transactionDateTime ?? null;
    receipt.analysisWarnings = obj.analysisWarnings;
    receipt.imageId = obj.imageId ?? null;
    return receipt;
  }

  isEmpty(): boolean {
    return this.vendor.isEmpty() &&
      this.items.every(item => item.isEmpty()) &&
      !this.transactionDateTime;
  }
}
