import { Injectable } from '@angular/core';

export interface Product {
  id: number; name: string; sku: string; category: string;
  price: number; cost: number; stock: number; status: 'active' | 'draft';
  variants: number; barcode: string;
  attributeValues?: Record<string, string>;
}

export interface InventoryItem {
  id: number; productName: string; sku: string; category: string;
  onHand: number; reserved: number; available: number; reorderPoint: number;
  store: string; lastUpdated: string; status: 'in-stock' | 'low' | 'out';
  attributeValues?: Record<string, string>;
}

export interface CategoryAttribute {
  key: string;
  label: string;
}

export interface ProductCategory {
  name: string;
  attributes: CategoryAttribute[];
}

export interface Customer {
  id: number; name: string; email: string; phone: string;
  totalOrders: number; totalSpent: number; loyaltyPoints: number;
  tier: 'Bronze' | 'Silver' | 'Gold' | 'Platinum'; joinDate: string; lastPurchase: string;
}

export interface Promotion {
  id: number; name: string; type: 'percentage' | 'fixed' | 'buyXGetY' | 'bundle';
  value: number; startDate: string; endDate: string;
  status: 'Active' | 'Scheduled' | 'Expired'; usageCount: number;
}

export interface User {
  /** `role` matches the seeded role names; `store: null` = all stores. */
  id: number; name: string; email: string; role: 'Admin' | 'Manager' | 'Cashier';
  store: string | null; status: 'Active' | 'Inactive'; lastLogin: string; initials: string;
}

@Injectable({ providedIn: 'root' })
export class StaticDataService {
  productCategories: ProductCategory[] = [
    { name: 'Tops', attributes: [{ key: 'size', label: 'Size' }, { key: 'color', label: 'Color' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Bottoms', attributes: [{ key: 'size', label: 'Size' }, { key: 'fit', label: 'Fit' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Shoes', attributes: [{ key: 'size', label: 'Size' }, { key: 'color', label: 'Color' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Accessories', attributes: [{ key: 'material', label: 'Material' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Dresses', attributes: [{ key: 'size', label: 'Size' }, { key: 'color', label: 'Color' }, { key: 'pattern', label: 'Pattern' }] },
    { name: 'Outerwear', attributes: [{ key: 'size', label: 'Size' }, { key: 'material', label: 'Material' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Activewear', attributes: [{ key: 'size', label: 'Size' }, { key: 'activity', label: 'Activity' }, { key: 'brand', label: 'Brand' }] },
    { name: 'Electronics', attributes: [{ key: 'type', label: 'Type' }, { key: 'voltage', label: 'Voltage' }, { key: 'brand', label: 'Brand' }] },
  ];

  getCategory(categoryName: string): ProductCategory | undefined {
    const name = categoryName.trim();
    if (!name) return undefined;
    return this.productCategories.find((c) => c.name.toLowerCase() === name.toLowerCase());
  }

  normalizeAttributeKey(key: string): string {
    return key
      .trim()
      .toLowerCase()
      .replace(/[^\p{L}\p{M}\p{N}_-]/gu, '')
      .replace(/_+/g, '_')
      .replace(/-+/g, '-');
  }

  addCategory(name: string): ProductCategory {
    const trimmed = name.trim();
    if (!trimmed) throw new Error('Category name is required.');
    const existing = this.getCategory(trimmed);
    if (existing) return existing;

    const next: ProductCategory = { name: trimmed, attributes: [] };
    this.productCategories.push(next);
    return next;
  }

  removeCategory(name: string): void {
    const existing = this.getCategory(name);
    if (!existing) return;
    this.productCategories = this.productCategories.filter((c) => c !== existing);
  }

  addAttribute(categoryName: string, key: string, label: string): void {
    const category = this.getCategory(categoryName);
    if (!category) throw new Error('Category not found.');

    const normalizedKey = this.normalizeAttributeKey(key);
    const normalizedLabel = label.trim();
    if (!normalizedKey) throw new Error('Attribute key is required.');
    if (!normalizedLabel) throw new Error('Attribute label is required.');

    const exists = category.attributes.some((a) => a.key.toLowerCase() === normalizedKey.toLowerCase());
    if (exists) return;

    category.attributes.push({ key: normalizedKey, label: normalizedLabel });
  }

  removeAttribute(categoryName: string, key: string): void {
    const category = this.getCategory(categoryName);
    if (!category) return;
    const normalizedKey = this.normalizeAttributeKey(key);
    category.attributes = category.attributes.filter((a) => a.key.toLowerCase() !== normalizedKey.toLowerCase());
  }

  readonly products: Product[] = [
    { id:1,  name:'Classic White T-Shirt',  sku:'TSH-CLS-001', category:'Tops',        price:45,  cost:15,  stock:124, status:'active', variants:3, barcode:'8901234560011', attributeValues: { size: 'M', color: 'White', brand: 'Urban Basic' } },
    { id:2,  name:'Slim Fit Jeans',          sku:'JNS-SLM-004', category:'Bottoms',     price:60,  cost:22,  stock:88,  status:'active', variants:5, barcode:'8901234560028', attributeValues: { size: '32', fit: 'Slim', brand: 'Denim Co' } },
    { id:3,  name:'Leather Belt',            sku:'BLT-LTH-012', category:'Accessories', price:25,  cost:8,   stock:45,  status:'active', variants:2, barcode:'8901234560035', attributeValues: { material: 'Leather', brand: 'Craft Line' } },
    { id:4,  name:'Running Sneakers',        sku:'SNK-RUN-007', category:'Shoes',       price:80,  cost:28,  stock:4,   status:'active', variants:4, barcode:'8901234560042', attributeValues: { size: '42', color: 'Black', brand: 'SprintX' } },
    { id:5,  name:'Summer Floral Dress',     sku:'DRS-SMR-008', category:'Dresses',     price:75,  cost:25,  stock:32,  status:'active', variants:3, barcode:'8901234560059', attributeValues: { size: 'S', color: 'Blue', pattern: 'Floral' } },
    { id:6,  name:'Zip-Up Hoodie',           sku:'HDY-ZIP-002', category:'Outerwear',   price:55,  cost:18,  stock:67,  status:'active', variants:4, barcode:'8901234560066', attributeValues: { size: 'L', material: 'Cotton Blend', brand: 'North Street' } },
    { id:7,  name:'Cargo Shorts',            sku:'SRT-CRG-003', category:'Bottoms',     price:40,  cost:12,  stock:3,   status:'active', variants:3, barcode:'8901234560073', attributeValues: { size: '34', fit: 'Relaxed', brand: 'Field Fit' } },
    { id:8,  name:'Canvas Tote Bag',         sku:'BAG-CVS-009', category:'Accessories', price:30,  cost:7,   stock:0,   status:'active', variants:2, barcode:'8901234560080', attributeValues: { material: 'Canvas', brand: 'Carry Co' } },
    { id:9,  name:'Denim Jacket',            sku:'JKT-DNM-005', category:'Outerwear',   price:90,  cost:32,  stock:21,  status:'active', variants:3, barcode:'8901234560097', attributeValues: { size: 'M', material: 'Denim', brand: 'StoneWash' } },
    { id:10, name:'Yoga Leggings',           sku:'LGG-YGA-011', category:'Activewear',  price:50,  cost:16,  stock:55,  status:'active', variants:4, barcode:'8901234560103', attributeValues: { size: 'S', activity: 'Yoga', brand: 'FlowFit' } },
    { id:11, name:'Polo Shirt Navy',         sku:'PLO-NVY-006', category:'Tops',        price:48,  cost:16,  stock:0,   status:'active', variants:3, barcode:'8901234560110', attributeValues: { size: 'L', color: 'Navy', brand: 'Classic Line' } },
    { id:12, name:'Canvas Sneakers',         sku:'SNK-CVS-015', category:'Shoes',       price:70,  cost:24,  stock:19,  status:'active', variants:3, barcode:'8901234560127', attributeValues: { size: '41', color: 'White', brand: 'StreetGo' } },
    { id:13, name:'Linen Blazer',            sku:'BLZ-LNN-013', category:'Outerwear',   price:120, cost:45,  stock:12,  status:'draft',  variants:2, barcode:'8901234560134', attributeValues: { size: 'M', material: 'Linen', brand: 'Refined Co' } },
    { id:14, name:'Silk Scarf',              sku:'SCF-SLK-014', category:'Accessories', price:35,  cost:10,  stock:28,  status:'active', variants:5, barcode:'8901234560141', attributeValues: { material: 'Silk', brand: 'Luxe Craft' } },
  ];

  readonly inventoryItems: InventoryItem[] = [
    { id:1,  productName:'Classic White T-Shirt', sku:'TSH-CLS-001', category:'Tops',        onHand:124, reserved:12, available:112, reorderPoint:20, store:'Downtown',  lastUpdated:'2026-02-28', status:'in-stock', attributeValues: { size: 'M', color: 'White', brand: 'Urban Basic' } },
    { id:2,  productName:'Slim Fit Jeans',         sku:'JNS-SLM-004', category:'Bottoms',     onHand:88,  reserved:5,  available:83,  reorderPoint:15, store:'Downtown',  lastUpdated:'2026-02-27', status:'in-stock', attributeValues: { size: '32', fit: 'Slim', brand: 'Denim Co' } },
    { id:3,  productName:'Leather Belt',           sku:'BLT-LTH-012', category:'Accessories', onHand:45,  reserved:2,  available:43,  reorderPoint:10, store:'Downtown',  lastUpdated:'2026-02-26', status:'in-stock', attributeValues: { material: 'Leather', brand: 'Craft Line' } },
    { id:4,  productName:'Running Sneakers',       sku:'SNK-RUN-007', category:'Shoes',       onHand:4,   reserved:1,  available:3,   reorderPoint:20, store:'Downtown',  lastUpdated:'2026-02-28', status:'low', attributeValues: { size: '42', color: 'Black', brand: 'SprintX' } },
    { id:5,  productName:'Summer Floral Dress',    sku:'DRS-SMR-008', category:'Dresses',     onHand:32,  reserved:4,  available:28,  reorderPoint:10, store:'Downtown',  lastUpdated:'2026-02-25', status:'in-stock', attributeValues: { size: 'S', color: 'Blue', pattern: 'Floral' } },
    { id:6,  productName:'Cargo Shorts',           sku:'SRT-CRG-003', category:'Bottoms',     onHand:3,   reserved:0,  available:3,   reorderPoint:15, store:'Uptown',    lastUpdated:'2026-02-28', status:'low', attributeValues: { size: '34', fit: 'Relaxed', brand: 'Field Fit' } },
    { id:7,  productName:'Canvas Tote Bag',        sku:'BAG-CVS-009', category:'Accessories', onHand:0,   reserved:0,  available:0,   reorderPoint:10, store:'Downtown',  lastUpdated:'2026-02-20', status:'out', attributeValues: { material: 'Canvas', brand: 'Carry Co' } },
    { id:8,  productName:'Denim Jacket',           sku:'JKT-DNM-005', category:'Outerwear',   onHand:21,  reserved:3,  available:18,  reorderPoint:8,  store:'Downtown',  lastUpdated:'2026-02-27', status:'in-stock', attributeValues: { size: 'M', material: 'Denim', brand: 'StoneWash' } },
    { id:9,  productName:'Polo Shirt Navy',        sku:'PLO-NVY-006', category:'Tops',        onHand:0,   reserved:0,  available:0,   reorderPoint:20, store:'Warehouse', lastUpdated:'2026-02-15', status:'out', attributeValues: { size: 'L', color: 'Navy', brand: 'Classic Line' } },
    { id:10, productName:'Yoga Leggings',          sku:'LGG-YGA-011', category:'Activewear',  onHand:5,   reserved:1,  available:4,   reorderPoint:15, store:'Downtown',  lastUpdated:'2026-02-28', status:'low', attributeValues: { size: 'S', activity: 'Yoga', brand: 'FlowFit' } },
  ];

  readonly customers: Customer[] = [
    { id:1,  name:'Sarah Johnson',  email:'sarah.j@email.com',    phone:'+1 555-0101', totalOrders:24, totalSpent:2840, loyaltyPoints:1420, tier:'Gold',     joinDate:'2024-03-15', lastPurchase:'2026-02-27' },
    { id:2,  name:'Michael Chen',   email:'m.chen@email.com',      phone:'+1 555-0102', totalOrders:15, totalSpent:1680, loyaltyPoints:840,  tier:'Silver',   joinDate:'2024-06-20', lastPurchase:'2026-02-25' },
    { id:3,  name:'Emma Williams',  email:'emma.w@email.com',      phone:'+1 555-0103', totalOrders:47, totalSpent:6200, loyaltyPoints:3100, tier:'Platinum', joinDate:'2023-11-01', lastPurchase:'2026-02-28' },
    { id:4,  name:'James Brown',    email:'james.b@email.com',     phone:'+1 555-0104', totalOrders:8,  totalSpent:640,  loyaltyPoints:320,  tier:'Bronze',   joinDate:'2025-01-10', lastPurchase:'2026-02-20' },
    { id:5,  name:'Olivia Davis',   email:'olivia.d@email.com',    phone:'+1 555-0105', totalOrders:31, totalSpent:3920, loyaltyPoints:1960, tier:'Gold',     joinDate:'2024-01-05', lastPurchase:'2026-02-26' },
    { id:6,  name:'William Taylor', email:'w.taylor@email.com',    phone:'+1 555-0106', totalOrders:5,  totalSpent:380,  loyaltyPoints:190,  tier:'Bronze',   joinDate:'2025-06-14', lastPurchase:'2026-02-18' },
    { id:7,  name:'Ava Martinez',   email:'ava.m@email.com',       phone:'+1 555-0107', totalOrders:19, totalSpent:2100, loyaltyPoints:1050, tier:'Silver',   joinDate:'2024-09-22', lastPurchase:'2026-02-24' },
    { id:8,  name:'Noah Anderson',  email:'noah.a@email.com',      phone:'+1 555-0108', totalOrders:62, totalSpent:8400, loyaltyPoints:4200, tier:'Platinum', joinDate:'2023-05-30', lastPurchase:'2026-02-28' },
  ];

  readonly promotions: Promotion[] = [
    { id:1, name:'Spring Sale 2026',       type:'percentage', value:20, startDate:'2026-03-01', endDate:'2026-03-31', status:'Scheduled', usageCount:0     },
    { id:2, name:'Clearance Discount',     type:'percentage', value:30, startDate:'2026-02-15', endDate:'2026-03-15', status:'Active',    usageCount:142   },
    { id:3, name:'Buy 2 Get 1 Free',       type:'buyXGetY',   value:0,  startDate:'2026-02-01', endDate:'2026-02-28', status:'Expired',   usageCount:89    },
    { id:4, name:'Loyalty Member Discount',type:'percentage', value:10, startDate:'2026-01-01', endDate:'2026-12-31', status:'Active',    usageCount:534   },
    { id:5, name:'New Collection Bundle',  type:'bundle',     value:15, startDate:'2026-03-10', endDate:'2026-04-10', status:'Scheduled', usageCount:0     },
    { id:6, name:'Flash Sale Friday',      type:'fixed',      value:5,  startDate:'2026-02-28', endDate:'2026-02-28', status:'Expired',   usageCount:67    },
  ];

  readonly users: User[] = [
    { id:1, name:'John Doe',      email:'john.doe@pms.com',      role:'Manager',  store:'Downtown Store',  status:'Active',   lastLogin:'2026-03-01', initials:'JD' },
    { id:2, name:'Emily Clark',   email:'emily.c@pms.com',       role:'Cashier',  store:'Downtown Store',  status:'Active',   lastLogin:'2026-03-01', initials:'EC' },
    { id:3, name:'Mark Rivera',   email:'mark.r@pms.com',        role:'Cashier',  store:'Uptown Store',    status:'Active',   lastLogin:'2026-02-28', initials:'MR' },
    { id:4, name:'Lisa Patel',    email:'lisa.p@pms.com',        role:'Manager',  store:'Uptown Store',    status:'Active',   lastLogin:'2026-02-27', initials:'LP' },
    { id:5, name:'Tom Wilson',    email:'tom.w@pms.com',         role:'Cashier',  store:'Downtown Store',  status:'Inactive', lastLogin:'2026-02-10', initials:'TW' },
    { id:6, name:'Admin User',    email:'admin@pms.com',         role:'Admin',    store:null,              status:'Active',   lastLogin:'2026-03-01', initials:'AU' },
  ];
}
