import type { Measurement } from './Measurement'
import type { Product } from './Product'

export class ReceiptItem {
  id: number | null = null;
  originalRecognizedName: string | null = null;
  product?: Product;
  name: string;
  quantity: number;
  measurement: Measurement;
  pricePerQuantity: number;

  constructor() {
    this.name = '';
    this.quantity = 0;
    this.measurement = 'pieces';
    this.pricePerQuantity = 0;
  }

  get price(): number {
    return this.quantity * this.pricePerQuantity;
  }

  static from({ price: _price, ...fields }: Omit<ReceiptItem, 'isEmpty'>): ReceiptItem {
    return Object.assign(new ReceiptItem(), fields);
  }
  
  isEmpty(): boolean {
    return (!this.name || this.name.trim() === '') &&
      (!this.originalRecognizedName || this.originalRecognizedName.trim() === '') &&
      (!this.quantity || this.quantity === 0) &&
      (!this.pricePerQuantity || this.pricePerQuantity === 0);
  }
}
