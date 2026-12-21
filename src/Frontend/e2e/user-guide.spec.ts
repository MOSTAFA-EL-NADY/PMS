import { APIRequestContext, Browser, Locator, Page, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { deflateSync } from 'node:zlib';
import { Session, apiContext, createStaff, registerTenant, signInWithStorage, testPassword } from './support/api';
import { Lang, tr } from './support/i18n';
import { Cell, XLSX_TYPE, xlsxFile } from './support/import-files';

/**
 * Screenshots for the user guide (docs/user-guide/{ar,en}/**.md), not a test gate. For each
 * language it registers a demo clothing shop through the API (EGP, Africa/Cairo, names in that
 * language), fills it with realistic data — branches, categories with attributes, products with
 * variants, barcodes and images, stock from a supplier invoice, suppliers, customers in every tier,
 * a week of sales, today's sales by three users (a void, a part-paid sale, returns, a sale for
 * review), purchase orders in every status, promotions, expenses, staff of every role — and then
 * saves one JPEG per screen state to docs/user-guide/images/<lang>/.
 *
 *   npx playwright test -c playwright.guide.config.ts
 *
 * Every image is its own step and a failing one doesn't stop the rest; the test fails at the end,
 * listing the images that are missing. CI runs it on demand (.github/workflows/user-guide-screens.yml).
 */

test.skip(!process.env['GUIDE_SHOTS'], 'User-guide screenshots only: run with playwright.guide.config.ts');

/** Every image the guide pages reference (the same names under images/ar and images/en). */
const ALL_SHOTS = [
  '00-introduction-shell.jpg',
  '01-sign-in-login.jpg', '01-sign-in-register.jpg', '01-sign-in-forgot-sent.jpg', '01-sign-in-forgot.jpg',
  '01-sign-in-temporary-password.jpg', '01-sign-in-change-password.jpg',
  '02-dashboard-today.jpg', '02-dashboard-low-stock.jpg',
  '03-pos-cart.jpg', '03-pos-discount.jpg', '03-pos-payment.jpg', '03-pos-success.jpg', '03-pos-partial.jpg',
  '03-pos-offline.jpg', '03-pos-offline-queue.jpg', '03-pos-cart-promotion.jpg', '03-pos-receipt-promotion.jpg',
  '04-sales-list.jpg', '04-sales-detail.jpg', '04-sales-void.jpg', '04-sales-collect.jpg', '04-sales-review.jpg',
  '05-returns-list.jpg', '05-returns-items.jpg', '05-returns-refund.jpg', '05-returns-done.jpg',
  '06-products-list.jpg', '06-products-form.jpg', '06-products-matrix.jpg',
  '07-categories-attributes.jpg',
  '08-inventory-overview.jpg', '08-inventory-adjust.jpg', '08-inventory-transfer.jpg', '08-inventory-history.jpg', '08-inventory-reorder.jpg',
  '09-customers-list.jpg', '09-customers-form.jpg', '09-customers-detail.jpg', '09-customers-adjust.jpg',
  '10-purchases-list.jpg', '10-purchases-po-editor.jpg', '10-purchases-invoice-editor.jpg', '10-purchases-detail.jpg',
  '10-purchases-receive-dialog.jpg', '10-purchases-quick-item.jpg', '10-purchases-import-review.jpg', '10-purchases-labels.jpg',
  '11-suppliers-list.jpg', '11-suppliers-form.jpg',
  '12-pricing-list.jpg', '12-pricing-form-percentage.jpg', '12-pricing-form-buyxgety.jpg',
  '13-reports-sales.jpg', '13-reports-cashiers.jpg', '13-reports-profit.jpg', '13-reports-stock.jpg',
  '14-expenses-list.jpg', '14-expenses-recurring.jpg', '14-expenses-add-recurring.jpg',
  '15-stores-list.jpg', '15-stores-edit.jpg',
  '16-users-list.jpg', '16-users-add.jpg', '16-users-reset.jpg',
  '17-settings-general.jpg', '17-settings-taxes.jpg', '17-settings-loyalty.jpg', '17-settings-receipts.jpg',
] as const;
type ShotFile = typeof ALL_SHOTS[number];

const VIEWPORT = { width: 1440, height: 900 };
const JPEG_QUALITY = 70;
/** A long page is captured whole, up to this height. */
const MAX_PAGE_HEIGHT = 2400;
const TIME_ZONE = 'Africa/Cairo';
const OTHER_ZONE = 'Asia/Riyadh';
const TAX_RATE = 14;
const DAY = 86_400_000;
const MINUTE = 60_000;

// ---------------------------------------------------------------- demo data, per language

type VariantKey = 'shirtS' | 'shirtM' | 'shirtL' | 'shirtMBlue' | 'trousersM' | 'trousersXL' | 'belt' | 'scarf' | 'shoes' | 'suit' | 'socks';
type StoreKey = 'downtown' | 'maadi' | 'warehouse' | 'jeddah';
type CustomerKey = 'khaled' | 'yasmin' | 'omar' | 'noura' | 'sara' | 'mohamed' | 'heba' | 'tarek' | 'salma';
type SupplierKey = 'fabrics' | 'nile' | 'orient' | 'fajr';

interface Demo {
  org: string; owner: string; phone: string; tax: string;
  stores: Record<StoreKey, string>;
  addresses: Record<StoreKey, string>;
  categories: { clothes: string; pants: string; shoes: string; accessories: string; suits: string };
  attrs: { size: string; color: string };
  colors: { white: string; blue: string; black: string; navy: string; grey: string };
  products: { shirt: string; trousers: string; belt: string; scarf: string; shoes: string; suit: string; socks: string; polo: string; jacket: string };
  suppliers: Record<SupplierKey, { name: string; contact: string; phone: string; email: string; address: string; notes: string }>;
  customers: Record<CustomerKey, { name: string; phone: string; email?: string; notes?: string }>;
  staff: { manager: string; cashier: string; newCashier: string; newUser: string };
  promos: { shirts10: string; summer: string; shirts20: string; b2g1: string; eid: string; summerForm: string; b2g1Form: string };
  expenses: { rent: string; cleaning: string; electricity: string; packaging: string; rentNote: string };
  text: {
    lineDiscountReason: string; voidReason: string; returnNote: string; adjustReason: string; stockCountReason: string;
    transferNote: string; transferNote2: string; receiveNote: string; closeReason: string; invoiceNote: string;
    receiptHeader: string; goodwill: string; birthday: string; newCustomer: string; newCustomerNotes: string;
    newSupplier: { name: string; contact: string; phone: string; email: string; address: string; notes: string };
    registerOrg: string; registerName: string; registerStore: string; matrixSizes: string; matrixColors: string;
  };
}

const DATA: Record<Lang, Demo> = {
  ar: {
    org: 'متجر النخبة للملابس', owner: 'أحمد سالم', phone: '+20 2 2575 1234', tax: 'ضريبة القيمة المضافة',
    stores: { downtown: 'فرع وسط البلد', maadi: 'فرع المعادي', warehouse: 'المستودع الرئيسي', jeddah: 'فرع جدة' },
    addresses: {
      downtown: '15 شارع طلعت حرب، وسط البلد، القاهرة', maadi: '9 شارع 9، المعادي، القاهرة',
      warehouse: 'المنطقة الصناعية، العبور', jeddah: 'شارع التحلية، جدة',
    },
    categories: { clothes: 'ملابس', pants: 'بناطيل', shoes: 'أحذية', accessories: 'إكسسوارات', suits: 'بدل' },
    attrs: { size: 'المقاس', color: 'اللون' },
    colors: { white: 'أبيض', blue: 'أزرق', black: 'أسود', navy: 'كحلي', grey: 'رمادي' },
    products: {
      shirt: 'قميص قطن', trousers: 'بنطلون ميلتون', belt: 'حزام جلد', scarf: 'كوفية صوف', shoes: 'حذاء جلد كلاسيك',
      suit: 'بدلة رجالي', socks: 'شراب قطن', polo: 'تيشيرت بولو', jacket: 'جاكيت جينز',
    },
    suppliers: {
      fabrics: { name: 'شركة الأقمشة الحديثة', contact: 'محمود عبد الله', phone: '0223901122', email: 'sales@modern-fabrics.example', address: 'شبرا الخيمة، القليوبية', notes: 'التوريد كل أسبوعين' },
      nile: { name: 'مصنع النيل للملابس', contact: 'سامح فوزي', phone: '0233445566', email: 'orders@nile-garments.example', address: 'المحلة الكبرى، الغربية', notes: '' },
      orient: { name: 'الشرق للإكسسوارات', contact: 'رانيا يوسف', phone: '0225558899', email: 'info@orient-acc.example', address: 'العتبة، القاهرة', notes: '' },
      fajr: { name: 'مؤسسة الفجر للتجارة', contact: 'حسن علي', phone: '0227771100', email: 'fajr@example.test', address: 'الإسكندرية', notes: 'متوقف عن التوريد' },
    },
    customers: {
      khaled: { name: 'خالد منصور', phone: '01001112221', email: 'khaled.m@example.test' },
      yasmin: { name: 'ياسمين فؤاد', phone: '01001112222', email: 'yasmin.f@example.test', notes: 'تفضل التواصل بالواتساب' },
      omar: { name: 'عمر حسن', phone: '01001112223' },
      noura: { name: 'نورا سمير', phone: '01001112224' },
      sara: { name: 'سارة محمود', phone: '01001112225' },
      mohamed: { name: 'محمد علي', phone: '01001112226' },
      heba: { name: 'هبة كمال', phone: '01001112227' },
      tarek: { name: 'طارق زكي', phone: '01001112228' },
      salma: { name: 'سلمى عادل', phone: '01001112229' },
    },
    staff: { manager: 'منى سمير', cashier: 'كريم حسن', newCashier: 'يوسف إبراهيم', newUser: 'ليلى مراد' },
    promos: {
      shirts10: 'خصم 10% على القمصان', summer: 'تخفيضات الصيف 10%', shirts20: 'القمصان: خصم 20 جنيه للقطعة',
      b2g1: 'اشترِ 2 والثالث مجانًا', eid: 'عروض العيد', summerForm: 'تخفيضات الصيف', b2g1Form: 'اشترِ 2 والثالث مجانًا - الأحزمة',
    },
    expenses: { rent: 'إيجار', cleaning: 'نظافة', electricity: 'كهرباء', packaging: 'مواد تغليف', rentNote: 'إيجار فرع وسط البلد' },
    text: {
      lineDiscountReason: 'عيب بسيط في الخياطة', voidReason: 'العميل غيّر رأيه', returnNote: 'المقاس صغير، سيعود للاستبدال',
      adjustReason: 'تصحيح جرد', stockCountReason: 'تصحيح جرد', transferNote: 'طلب الفرع لنهاية الأسبوع', transferNote2: 'تزويد الفرع بمقاسات كبيرة',
      receiveNote: 'وصل جزء من الأحزمة وتغير سعر الشراب', closeReason: 'المورد لا يملك باقي الكمية', invoiceNote: 'فاتورة التوريد الأولى',
      receiptHeader: 'الاستبدال خلال 14 يومًا بالإيصال', goodwill: 'تعويض عن تأخر التوصيل', birthday: 'هدية عيد ميلاد',
      newCustomer: 'منى عادل', newCustomerNotes: 'تفضل الرسائل النصية',
      newSupplier: { name: 'مصنع الدلتا للتريكو', contact: 'إيمان شريف', phone: '0403334455', email: 'delta.knit@example.test', address: 'طنطا، الغربية', notes: 'خصم 5% للدفع النقدي' },
      registerOrg: 'متجر النخبة للملابس', registerName: 'أحمد سالم', registerStore: 'فرع وسط البلد',
      matrixSizes: 'صغير، وسط، كبير', matrixColors: 'أبيض، كحلي',
    },
  },
  en: {
    org: 'Elite Clothing', owner: 'Ahmed Salem', phone: '+20 2 2575 1234', tax: 'VAT',
    stores: { downtown: 'Downtown Store', maadi: 'Maadi Store', warehouse: 'Main Warehouse', jeddah: 'Jeddah Store' },
    addresses: {
      downtown: '15 Talaat Harb St, Downtown, Cairo', maadi: '9 Road 9, Maadi, Cairo',
      warehouse: 'Industrial Zone, El Obour', jeddah: 'Tahlia St, Jeddah',
    },
    categories: { clothes: 'Clothes', pants: 'Trousers', shoes: 'Shoes', accessories: 'Accessories', suits: 'Suits' },
    attrs: { size: 'Size', color: 'Color' },
    colors: { white: 'White', blue: 'Blue', black: 'Black', navy: 'Navy', grey: 'Grey' },
    products: {
      shirt: 'Cotton Shirt', trousers: 'Fleece Trousers', belt: 'Leather Belt', scarf: 'Wool Scarf', shoes: 'Classic Leather Shoes',
      suit: "Men's Suit", socks: 'Cotton Socks', polo: 'Polo T-Shirt', jacket: 'Denim Jacket',
    },
    suppliers: {
      fabrics: { name: 'Modern Fabrics Co.', contact: 'Mahmoud Abdallah', phone: '0223901122', email: 'sales@modern-fabrics.example', address: 'Shubra El Kheima, Qalyubia', notes: 'Delivers every two weeks' },
      nile: { name: 'Nile Garments Factory', contact: 'Sameh Fawzy', phone: '0233445566', email: 'orders@nile-garments.example', address: 'El Mahalla El Kubra, Gharbia', notes: '' },
      orient: { name: 'Orient Accessories', contact: 'Rania Youssef', phone: '0225558899', email: 'info@orient-acc.example', address: 'Ataba, Cairo', notes: '' },
      fajr: { name: 'Al Fajr Trading', contact: 'Hassan Ali', phone: '0227771100', email: 'fajr@example.test', address: 'Alexandria', notes: 'No longer supplies us' },
    },
    customers: {
      khaled: { name: 'Khaled Mansour', phone: '01001112221', email: 'khaled.m@example.test' },
      yasmin: { name: 'Yasmin Fouad', phone: '01001112222', email: 'yasmin.f@example.test', notes: 'Prefers WhatsApp' },
      omar: { name: 'Omar Hassan', phone: '01001112223' },
      noura: { name: 'Noura Samir', phone: '01001112224' },
      sara: { name: 'Sara Mahmoud', phone: '01001112225' },
      mohamed: { name: 'Mohamed Ali', phone: '01001112226' },
      heba: { name: 'Heba Kamal', phone: '01001112227' },
      tarek: { name: 'Tarek Zaki', phone: '01001112228' },
      salma: { name: 'Salma Adel', phone: '01001112229' },
    },
    staff: { manager: 'Mona Samir', cashier: 'Karim Hassan', newCashier: 'Youssef Ibrahim', newUser: 'Laila Mourad' },
    promos: {
      shirts10: '10% on shirts', summer: 'Summer sale 10%', shirts20: 'Shirts 20.00 off each',
      b2g1: 'Buy 2 get 1 free', eid: 'Eid offers', summerForm: 'Summer sale', b2g1Form: 'Buy 2 get 1 free - belts',
    },
    expenses: { rent: 'Rent', cleaning: 'Cleaning', electricity: 'Electricity', packaging: 'Packaging', rentNote: 'Downtown Store rent' },
    text: {
      lineDiscountReason: 'Small stitching flaw', voidReason: 'Customer changed their mind', returnNote: 'Too small, will come back to exchange',
      adjustReason: 'Stock count correction', stockCountReason: 'Stock count correction', transferNote: 'Branch request for the weekend', transferNote2: 'Large sizes for the branch',
      receiveNote: 'Part of the belts arrived; socks price changed', closeReason: 'Supplier has no more stock', invoiceNote: 'First stock delivery',
      receiptHeader: 'Exchanges within 14 days with the receipt', goodwill: 'Goodwill for a late delivery', birthday: 'Birthday gift',
      newCustomer: 'Mona Adel', newCustomerNotes: 'Prefers SMS',
      newSupplier: { name: 'Delta Knitwear', contact: 'Eman Sherif', phone: '0403334455', email: 'delta.knit@example.test', address: 'Tanta, Gharbia', notes: '5% off for cash payment' },
      registerOrg: 'Elite Clothing', registerName: 'Ahmed Salem', registerStore: 'Downtown Store',
      matrixSizes: 'S, M, L', matrixColors: 'White, Navy',
    },
  },
};

// ---------------------------------------------------------------- small helpers

const round2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;

/** Today in the business's zone, as yyyy-MM-dd. */
const businessDay = (offsetDays = 0) => {
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());
  const d = new Date(`${today}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + offsetDays);
  return d.toISOString().slice(0, 10);
};
const firstOfMonth = () => `${businessDay().slice(0, 8)}01`;

/** An EAN-13 with its check digit, from 12 digits. */
function ean13(first12: string): string {
  const sum = [...first12].reduce((s, ch, i) => s + Number(ch) * (i % 2 === 0 ? 1 : 3), 0);
  return first12 + String((10 - (sum % 10)) % 10);
}

const skuOf = (name: string, ...parts: string[]) => [name.trim().split(/\s+/).join('-'), ...parts].join('-');

// A tiny PNG encoder, so the products get real pictures without an image library.
const CRC_TABLE = Array.from({ length: 256 }, (_, n) => {
  let c = n;
  for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
  return c >>> 0;
});
function crc32(buf: Buffer): number {
  let c = 0xffffffff;
  for (const b of buf) c = CRC_TABLE[(c ^ b) & 0xff] ^ (c >>> 8);
  return (c ^ 0xffffffff) >>> 0;
}
function pngChunk(type: string, data: Buffer): Buffer {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(body));
  return Buffer.concat([len, body, crc]);
}
function png(width: number, height: number, pixel: (x: number, y: number) => [number, number, number]): Buffer {
  const raw = Buffer.alloc((width * 3 + 1) * height);
  for (let y = 0; y < height; y++) {
    const row = y * (width * 3 + 1);
    raw[row] = 0;
    for (let x = 0; x < width; x++) {
      const [r, g, b] = pixel(x, y);
      raw[row + 1 + x * 3] = r; raw[row + 2 + x * 3] = g; raw[row + 3 + x * 3] = b;
    }
  }
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0); header.writeUInt32BE(height, 4);
  header[8] = 8; header[9] = 2; header[10] = 0; header[11] = 0; header[12] = 0;
  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    pngChunk('IHDR', header), pngChunk('IDAT', deflateSync(raw)), pngChunk('IEND', Buffer.alloc(0)),
  ]);
}
/** A flat product picture: a shirt (with sleeves and a collar) or trousers, on a soft background. */
function productPicture(kind: 'shirt' | 'trousers', color: [number, number, number]): Buffer {
  const size = 320;
  const shade = (c: [number, number, number], f: number): [number, number, number] => [c[0] * f, c[1] * f, c[2] * f].map(v => Math.max(0, Math.min(255, Math.round(v)))) as [number, number, number];
  return png(size, size, (x, y) => {
    const bg = 236 - Math.round((y / size) * 18);
    const background: [number, number, number] = [bg, bg, bg + 4];
    if (kind === 'shirt') {
      const inBody = x >= 100 && x <= 220 && y >= 70 && y <= 270;
      const sleeveL = y >= 70 && y <= 150 && x >= 50 && x < 100 && (x - 50) >= (y - 70) * 0.35;
      const sleeveR = y >= 70 && y <= 150 && x > 220 && x <= 270 && (270 - x) >= (y - 70) * 0.35;
      const collar = y >= 70 && y <= 110 && Math.abs(x - 160) <= (110 - y) * 0.6;
      if (collar) return shade(color, 0.7);
      if (inBody && Math.abs(x - 160) <= 1 && y > 110) return shade(color, 0.8);
      if (inBody || sleeveL || sleeveR) return color;
      return background;
    }
    const waist = y >= 50 && y <= 80 && x >= 100 && x <= 220;
    const legL = y > 80 && y <= 280 && x >= 100 + (y - 80) * 0.05 && x <= 155;
    const legR = y > 80 && y <= 280 && x >= 165 && x <= 220 - (y - 80) * 0.05;
    if (waist) return shade(color, 0.8);
    if (legL || legR) return color;
    return background;
  });
}

// ---------------------------------------------------------------- API

class Api {
  private constructor(private readonly ctx: APIRequestContext) {}
  static async as(token: string): Promise<Api> { return new Api(await apiContext(token)); }
  async call<T>(method: 'get' | 'post' | 'put', url: string, data?: unknown): Promise<T> {
    const r = await this.ctx[method](url, data === undefined ? undefined : { data });
    if (!r.ok()) throw new Error(`${method.toUpperCase()} ${url} failed: ${r.status()} ${await r.text()}`);
    return ((await r.json()) as { data: T }).data;
  }
  get<T>(url: string) { return this.call<T>('get', url); }
  post<T>(url: string, data?: unknown) { return this.call<T>('post', url, data); }
  put<T>(url: string, data?: unknown) { return this.call<T>('put', url, data); }
  async upload(url: string, file: { name: string; mimeType: string; buffer: Buffer }): Promise<void> {
    const r = await this.ctx.post(url, { multipart: { file } });
    if (!r.ok()) throw new Error(`upload ${url} failed: ${r.status()} ${await r.text()}`);
  }
  dispose() { return this.ctx.dispose(); }
}

interface Variant { key: VariantKey; productId: string; variantId: string; sku: string; barcode: string; price: number; cost: number; name: string }
interface OrderDto { id: string; number: string; totalAmount: number; lines: { id: string; variantId: string; sku: string }[] }
interface OrderSummary { id: string; number: string; totalAmount: number; balanceDue: number; transactionDateTime: string; customer?: string | null; status: string }
interface PoDto { id: string; lines: { id: string; variantId: string }[] }

interface Seeded {
  owner: Session; manager: Session; cashier: Session;
  newCashier: { email: string; password: string };
  stores: Record<StoreKey, string>;
  categories: Record<keyof Demo['categories'], string>;
  v: Record<VariantKey, Variant>;
  customers: Record<CustomerKey, string>;
  suppliers: Record<SupplierKey, string>;
  po: { partial: string; ordered: string; labels: string };
  promos: { shirts10: string; summer: string; shirts20: string };
}

type Line = { v: VariantKey; q: number; discountPercent?: number };

/** Lines priced as the server prices them: tax per line on what is left after the line's discount. */
function priceLines(seed: Pick<Seeded, 'v'>, lines: Line[]) {
  return lines.map(l => {
    const v = seed.v[l.v];
    const gross = round2(v.price * l.q);
    const discount = l.discountPercent ? round2(gross * l.discountPercent / 100) : 0;
    const net = round2(gross - discount);
    const tax = round2(net * TAX_RATE / 100);
    return { ...l, variant: v, gross, discount, net, tax, total: round2(net + tax) };
  });
}
const totalOf = (priced: { total: number }[]) => round2(priced.reduce((s, l) => s + l.total, 0));

async function seedBusiness(lang: Lang, D: Demo): Promise<Seeded> {
  const owner = await registerTenant({
    lang, organizationName: D.org, fullName: D.owner, storeName: D.stores.downtown, currencyCode: 'EGP', timeZone: TIME_ZONE,
  });
  const api = await Api.as(owner.token);
  const now = Date.now();

  // Business, branches, tax, loyalty, receipts.
  await api.put('settings/general/business', { businessName: D.org, contactPhone: D.phone });
  const first = (await api.get<{ items: { id: string; name: string }[] }>('store?includeInactive=true&pageSize=200')).items[0];
  await api.put(`store/${first.id}`, { name: D.stores.downtown, address: D.addresses.downtown, isWarehouse: false, isActive: true, timeZone: TIME_ZONE });
  const maadi = await api.post<string>('store', { name: D.stores.maadi, address: D.addresses.maadi, isWarehouse: false, isActive: true, timeZone: TIME_ZONE });
  const warehouse = await api.post<string>('store', { name: D.stores.warehouse, address: D.addresses.warehouse, isWarehouse: true, isActive: true, timeZone: TIME_ZONE });
  const jeddah = await api.post<string>('store', { name: D.stores.jeddah, address: D.addresses.jeddah, isWarehouse: false, isActive: false, timeZone: OTHER_ZONE });
  const stores: Record<StoreKey, string> = { downtown: first.id, maadi, warehouse, jeddah };

  await api.put('tax-rate/default', { name: D.tax, ratePercent: TAX_RATE });
  await api.put('loyalty/settings', {
    isEnabled: true, amountPerPoint: 10, silverThreshold: 500, goldThreshold: 2000, platinumThreshold: 5000,
    redemptionEnabled: true, pointValue: 0.10, minRedeemPoints: 100,
  });
  await api.put('settings/receipt', { headerNote: D.text.receiptHeader, footerMessage: null, showStoreAddress: true, showBusinessPhone: true, showPoints: true });

  // Catalog: categories with attributes, products with variants and barcodes.
  const attributes = [{ key: 'size', label: D.attrs.size }, { key: 'color', label: D.attrs.color }];
  const categories = {
    clothes: await api.post<string>('category', { name: D.categories.clothes, attributes }),
    pants: await api.post<string>('category', { name: D.categories.pants, attributes }),
    shoes: await api.post<string>('category', { name: D.categories.shoes }),
    accessories: await api.post<string>('category', { name: D.categories.accessories }),
    suits: await api.post<string>('category', { name: D.categories.suits }),
  };
  const internal = (await api.post<{ barcode: string }>('product/barcodes/internal')).barcode;
  const P = D.products;
  const variant = (sku: string, barcode: string, cost: number, price: number, values: Record<string, string>, isPrimary = false) =>
    ({ sku, barcode, costPrice: cost, sellingPrice: price, isPrimary, isActive: true, attributeValues: values });
  const products: { name: string; category: string; price: number; cost: number; variants: ReturnType<typeof variant>[] }[] = [
    {
      name: P.shirt, category: D.categories.clothes, price: 200, cost: 120, variants: [
        variant(skuOf(P.shirt, 'S', D.colors.white), ean13('622100000001'), 120, 200, { size: 'S', color: D.colors.white }, true),
        variant(skuOf(P.shirt, 'M', D.colors.white), ean13('622100000002'), 120, 200, { size: 'M', color: D.colors.white }),
        variant(skuOf(P.shirt, 'L', D.colors.white), ean13('622100000003'), 120, 200, { size: 'L', color: D.colors.white }),
        // Priced below its cost on purpose: the catalog flags it.
        variant(skuOf(P.shirt, 'M', D.colors.blue), internal, 120, 110, { size: 'M', color: D.colors.blue }),
      ],
    },
    {
      name: P.trousers, category: D.categories.pants, price: 300, cost: 250, variants: [
        variant(skuOf(P.trousers, 'M', D.colors.black), ean13('622100000004'), 250, 300, { size: 'M', color: D.colors.black }, true),
        variant(skuOf(P.trousers, 'XL', D.colors.black), ean13('622100000005'), 250, 300, { size: 'XL', color: D.colors.black }),
      ],
    },
    { name: P.belt, category: D.categories.accessories, price: 150, cost: 100, variants: [variant('BLT-100', ean13('622100000006'), 100, 150, {}, true)] },
    { name: P.scarf, category: D.categories.accessories, price: 90, cost: 45, variants: [variant('SCF-200', '', 45, 90, {}, true)] },
    { name: P.shoes, category: D.categories.shoes, price: 650, cost: 400, variants: [variant('SHO-300', ean13('622100000007'), 400, 650, {}, true)] },
    { name: P.suit, category: D.categories.suits, price: 4500, cost: 2800, variants: [variant('SUT-400', ean13('622100000008'), 2800, 4500, {}, true)] },
    { name: P.socks, category: D.categories.accessories, price: 40, cost: 15, variants: [variant('SOX-500', ean13('622100000009'), 15, 40, {}, true)] },
  ];
  const productIds: Record<string, string> = {};
  for (const p of products) {
    productIds[p.name] = await api.post<string>('product', {
      name: p.name, category: p.category, price: p.price, cost: p.cost, status: 'active',
      variants: p.variants.map(v => ({ ...v, barcode: v.barcode || null })),
    });
  }
  const listed = (await api.get<{ items: { id: string; variantId: string; sku: string }[] }>('product?pageSize=200')).items;
  const keyed: [VariantKey, string, number][] = [
    ['shirtS', P.shirt, 0], ['shirtM', P.shirt, 1], ['shirtL', P.shirt, 2], ['shirtMBlue', P.shirt, 3],
    ['trousersM', P.trousers, 0], ['trousersXL', P.trousers, 1],
    ['belt', P.belt, 0], ['scarf', P.scarf, 0], ['shoes', P.shoes, 0], ['suit', P.suit, 0], ['socks', P.socks, 0],
  ];
  const v = {} as Record<VariantKey, Variant>;
  for (const [key, name, index] of keyed) {
    const spec = products.find(p => p.name === name)!.variants[index];
    const row = listed.find(r => r.sku === spec.sku);
    if (!row) throw new Error(`variant ${spec.sku} not listed`);
    v[key] = { key, productId: productIds[name], variantId: row.variantId, sku: spec.sku, barcode: spec.barcode, price: spec.sellingPrice, cost: spec.costPrice, name };
  }

  // Pictures: two of the shirt (one primary), one of the trousers.
  await api.upload(`product/${v.shirtS.productId}/media`, { name: 'shirt-white.png', mimeType: 'image/png', buffer: productPicture('shirt', [250, 250, 250]) });
  await api.upload(`product/${v.shirtS.productId}/media`, { name: 'shirt-blue.png', mimeType: 'image/png', buffer: productPicture('shirt', [70, 120, 200]) });
  await api.upload(`product/${v.trousersM.productId}/media`, { name: 'trousers.png', mimeType: 'image/png', buffer: productPicture('trousers', [45, 45, 52]) });

  // Suppliers.
  const suppliers = {} as Record<SupplierKey, string>;
  for (const key of ['fabrics', 'nile', 'orient', 'fajr'] as SupplierKey[]) {
    const s = D.suppliers[key];
    suppliers[key] = (await api.post<{ id: string }>('suppliers', {
      name: s.name, contactName: s.contact, phone: s.phone, email: s.email, address: s.address, notes: s.notes || null,
    })).id;
  }
  await api.put(`suppliers/${suppliers.fajr}/active`, { isActive: false });

  // Stock: the first delivery is a supplier invoice (it also teaches the supplier's code for one item).
  const stockLines: [VariantKey, number][] = [
    ['shirtS', 30], ['shirtM', 25], ['shirtL', 25], ['shirtMBlue', 10], ['trousersM', 20], ['trousersXL', 12],
    ['belt', 25], ['scarf', 8], ['shoes', 6], ['suit', 40], ['socks', 12],
  ];
  const stockInvoice = await api.post<PoDto>('purchase-orders/invoices', {
    id: randomUUID(), supplierId: suppliers.fabrics, storeId: stores.downtown, supplierInvoiceNumber: 'MF-2026-0412', notes: D.text.invoiceNote,
    lines: stockLines.map(([k, q]) => ({ variantId: v[k].variantId, quantity: q, unitCost: v[k].cost })),
    priceUpdates: [], supplierItemCodes: [{ variantId: v.shirtS.variantId, code: 'MF-101' }],
  });
  await api.post(`purchase-orders/${stockInvoice.id}/payments`, { id: randomUUID(), amount: 50_000, note: null });
  const adjust = async (store: StoreKey, key: VariantKey, quantity: number) =>
    api.post('inventory/adjust', { variantId: v[key].variantId, storeId: stores[store], quantityChange: quantity, reason: D.text.invoiceNote });
  for (const [k, q] of [['shirtS', 12], ['shirtM', 4], ['trousersM', 8], ['belt', 2], ['suit', 5]] as [VariantKey, number][]) await adjust('maadi', k, q);
  for (const [k, q] of [['shirtL', 50], ['trousersXL', 40], ['socks', 100]] as [VariantKey, number][]) await adjust('warehouse', k, q);
  await api.post('inventory/transfer', {
    sourceStoreId: stores.downtown, destinationStoreId: stores.maadi, notes: D.text.transferNote, items: [{ variantId: v.shirtL.variantId, quantity: 5 }],
  });
  await api.post('inventory/transfer', {
    sourceStoreId: stores.warehouse, destinationStoreId: stores.maadi, notes: D.text.transferNote2,
    items: [{ variantId: v.trousersXL.variantId, quantity: 10 }, { variantId: v.shirtL.variantId, quantity: 6 }],
  });

  // Customers.
  const customers = {} as Record<CustomerKey, string>;
  for (const key of Object.keys(D.customers) as CustomerKey[]) {
    const c = D.customers[key];
    customers[key] = (await api.post<{ id: string }>('customers', { name: c.name, phone: c.phone, email: c.email ?? null, notes: c.notes ?? null })).id;
  }
  await api.put(`customers/${customers.tarek}/active`, { isActive: false });

  // A week of sales (synced as offline sales, the one API that takes a past time), plus older
  // customer purchases that put them in their tiers, and a scarf that last sold 45 days ago.
  const sync = (api2: Api, sales: { id?: string; daysAgo: number; slot?: number; store: StoreKey; lines: Line[]; method: string; customer?: CustomerKey }[]) =>
    api2.post<{ results: { id: string; status: string; number?: string; reviewReasons?: string[] }[] }>('pos/sync', {
      sales: sales.map(s => {
        const priced = priceLines({ v }, s.lines);
        return {
          id: s.id ?? randomUUID(), storeId: stores[s.store], customerId: s.customer ? customers[s.customer] : null,
          transactionDateTime: new Date(now - s.daysAgo * DAY - (s.slot ?? 0) * 47 * MINUTE - MINUTE).toISOString(),
          lines: priced.map(l => ({ variantId: l.variant.variantId, quantity: l.q, unitPrice: l.variant.price, taxRatePercent: TAX_RATE, discounts: [] })),
          payments: [{ method: s.method, amount: totalOf(priced) }],
        };
      }),
    });
  const maadiTrousersSaleId = randomUUID(); // returned below
  const history: Parameters<typeof sync>[1] = [
    { daysAgo: 1, slot: 0, store: 'downtown', lines: [{ v: 'shirtS', q: 1 }, { v: 'belt', q: 1 }], method: 'cash' },
    { daysAgo: 1, slot: 1, store: 'downtown', lines: [{ v: 'trousersM', q: 1 }], method: 'card' },
    { daysAgo: 1, slot: 2, store: 'maadi', lines: [{ v: 'shirtS', q: 2 }], method: 'wallet' },
    { daysAgo: 1, slot: 3, store: 'downtown', lines: [{ v: 'socks', q: 2 }], method: 'cash' },
    { daysAgo: 2, slot: 0, store: 'downtown', lines: [{ v: 'shirtM', q: 1 }, { v: 'shirtL', q: 1 }], method: 'card' },
    // Three belts where only two were left: the branch goes below zero and needs a count.
    { daysAgo: 2, slot: 1, store: 'maadi', lines: [{ v: 'belt', q: 3 }], method: 'cash' },
    { daysAgo: 2, slot: 2, store: 'downtown', lines: [{ v: 'suit', q: 1 }], method: 'card' },
    { id: maadiTrousersSaleId, daysAgo: 3, slot: 0, store: 'maadi', lines: [{ v: 'trousersM', q: 1 }], method: 'wallet' },
    { daysAgo: 3, slot: 1, store: 'downtown', lines: [{ v: 'shirtS', q: 1 }], method: 'cash' },
    { daysAgo: 3, slot: 2, store: 'downtown', lines: [{ v: 'belt', q: 1 }, { v: 'socks', q: 1 }], method: 'wallet' },
    { daysAgo: 4, slot: 0, store: 'downtown', lines: [{ v: 'shirtL', q: 2 }], method: 'cash' },
    { daysAgo: 4, slot: 1, store: 'maadi', lines: [{ v: 'shirtM', q: 1 }], method: 'card' },
    { daysAgo: 5, slot: 0, store: 'downtown', lines: [{ v: 'trousersXL', q: 1 }], method: 'card' },
    { daysAgo: 5, slot: 1, store: 'downtown', lines: [{ v: 'shirtS', q: 1 }, { v: 'trousersM', q: 1 }], method: 'cash' },
    { daysAgo: 6, slot: 0, store: 'maadi', lines: [{ v: 'shirtS', q: 1 }], method: 'cash' },
    { daysAgo: 6, slot: 1, store: 'downtown', lines: [{ v: 'belt', q: 2 }], method: 'card' },
    { daysAgo: 7, slot: 0, store: 'downtown', lines: [{ v: 'shirtM', q: 2 }], method: 'wallet' },
    { daysAgo: 7, slot: 1, store: 'downtown', lines: [{ v: 'suit', q: 1 }], method: 'cash' },
    { daysAgo: 60, store: 'downtown', lines: [{ v: 'suit', q: 12 }], method: 'card', customer: 'khaled' },
    { daysAgo: 50, store: 'downtown', lines: [{ v: 'suit', q: 4 }], method: 'card', customer: 'yasmin' },
    { daysAgo: 45, store: 'downtown', lines: [{ v: 'scarf', q: 2 }], method: 'cash' },
    { daysAgo: 40, store: 'downtown', lines: [{ v: 'suit', q: 1 }, { v: 'shirtL', q: 1 }], method: 'cash', customer: 'omar' },
    { daysAgo: 35, store: 'downtown', lines: [{ v: 'suit', q: 1 }], method: 'card', customer: 'noura' },
    { daysAgo: 25, store: 'downtown', lines: [{ v: 'shirtS', q: 2 }], method: 'cash', customer: 'sara' },
    { daysAgo: 20, store: 'downtown', lines: [{ v: 'shirtM', q: 1 }], method: 'cash', customer: 'yasmin' },
    { daysAgo: 15, store: 'downtown', lines: [{ v: 'belt', q: 1 }], method: 'cash', customer: 'heba' },
  ];
  const synced = await sync(api, history);
  const rejected = synced.results.filter(r => r.status === 'rejected');
  if (rejected.length) throw new Error(`history sales rejected: ${JSON.stringify(rejected)}`);

  // Staff: a manager for every branch, a cashier at Downtown, and a new cashier at Maadi who has
  // not signed in yet (still on the temporary password).
  const manager = await createStaff(owner, { role: 'Manager', name: D.staff.manager, lang });
  const cashier = await createStaff(owner, { role: 'Cashier', name: D.staff.cashier, lang, storeId: stores.downtown });
  const newCashier = { email: `guide-${lang}-${randomUUID().slice(0, 8)}@example.test`, password: testPassword() };
  await api.post('users', {
    username: D.staff.newCashier, email: newCashier.email, password: newCashier.password, role: 'Cashier', storeId: stores.maadi, preferredLanguage: lang,
  });

  // Today: sales by three people, a void, a part-paid sale collected later, returns, a points sale.
  const till = await Api.as(cashier.token);
  const floor = await Api.as(manager.token);
  const checkout = (by: Api, store: StoreKey, lines: Line[], payments: { method: string; amount?: number; points?: number }[], extra: Record<string, unknown> = {}) => {
    const priced = priceLines({ v }, lines);
    // A payment without an amount pays what is left of the total.
    let rest = totalOf(priced);
    const pays = payments.map(p => {
      const amount = p.amount ?? rest;
      rest = round2(rest - amount);
      return { method: p.method, amount, ...(p.points ? { points: p.points } : {}) };
    });
    return by.post<OrderDto>('pos/checkout', {
      storeId: stores[store],
      lines: priced.map(l => ({ variantId: l.variant.variantId, quantity: l.q, ...(l.discountPercent ? { discount: { kind: 'percent', value: l.discountPercent } } : {}) })),
      payments: pays, ...extra,
    });
  };
  const k1 = await checkout(till, 'downtown', [{ v: 'belt', q: 2 }], [{ method: 'cash' }]);
  await checkout(till, 'downtown', [{ v: 'trousersM', q: 1 }], [{ method: 'card' }]);
  await checkout(till, 'downtown', [{ v: 'socks', q: 2, discountPercent: 5 }], [{ method: 'wallet' }]);
  await checkout(floor, 'maadi', [{ v: 'shirtS', q: 1 }], [{ method: 'card' }]);
  const voided = await checkout(api, 'downtown', [{ v: 'socks', q: 1 }], [{ method: 'cash' }]);
  await api.post(`pos/orders/${voided.id}/void`, { reason: D.text.voidReason });
  const salma = await checkout(api, 'downtown', [{ v: 'trousersM', q: 1 }], [{ method: 'cash', amount: 100 }], { customerId: customers.salma, payLater: true });
  await till.post(`pos/orders/${salma.id}/collect`, { method: 'card' });
  const y1 = await checkout(api, 'downtown', [{ v: 'shirtS', q: 2 }], [{ method: 'card' }], { customerId: customers.yasmin });
  // A belt paid partly with 150 points (15.00) and the rest in cash.
  await checkout(api, 'downtown', [{ v: 'belt', q: 1 }], [{ method: 'points', amount: 15, points: 150 }, { method: 'cash' }], { customerId: customers.yasmin });

  const lineOf = (order: OrderDto, key: VariantKey) => order.lines.find(l => l.variantId === v[key].variantId)!.id;
  await api.post('returns', {
    orderId: k1.id, storeId: stores.downtown, reason: 'changedMind', refundMethod: 'cash',
    lines: [{ orderLineId: lineOf(k1, 'belt'), quantity: 1, condition: 'good', restock: true }],
  });
  await api.post('returns', {
    orderId: y1.id, storeId: stores.downtown, reason: 'defective', refundMethod: 'card',
    lines: [{ orderLineId: lineOf(y1, 'shirtS'), quantity: 1, condition: 'damaged', restock: false }],
  });
  const maadiSale = await api.get<OrderDto>(`pos/orders/${maadiTrousersSaleId}`);
  await api.post('returns', {
    orderId: maadiSale.id, storeId: stores.maadi, reason: 'wrongSize', refundMethod: 'wallet',
    lines: [{ orderLineId: lineOf(maadiSale, 'trousersM'), quantity: 1, condition: 'likeNew', restock: true }],
  });

  // Points: a goodwill gift, and a customer with a negative balance.
  await api.post(`customers/${customers.yasmin}/loyalty/adjustments`, { points: 50, note: D.text.birthday });
  await api.post(`customers/${customers.heba}/loyalty/adjustments`, { points: -40, note: D.text.adjustReason });

  // A sale the cashier rang up offline with a 15% discount, above the 10% limit: it needs a review.
  const reviewSale = await till.post<{ results: { status: string; reviewReasons?: string[] }[] }>('pos/sync', {
    sales: [{
      id: randomUUID(), storeId: stores.downtown, transactionDateTime: new Date(Date.now() - 20 * MINUTE).toISOString(),
      lines: [{ variantId: v.shirtS.variantId, quantity: 1, unitPrice: 200, taxRatePercent: TAX_RATE,
        discounts: [{ source: 'line', kind: 'percent', value: 15, amount: 30 }] }],
      payments: [{ method: 'cash', amount: 193.8 }],
    }],
  });
  if (reviewSale.results[0]?.status === 'rejected') throw new Error(`review sale rejected: ${JSON.stringify(reviewSale.results[0])}`);
  await till.dispose();
  await floor.dispose();

  // Purchases in every status.
  const po = (supplier: SupplierKey, store: StoreKey, lines: [VariantKey, number, number?][]) => api.post<PoDto>('purchase-orders', {
    supplierId: suppliers[supplier], storeId: stores[store], notes: null,
    lines: lines.map(([k, q, cost]) => ({ variantId: v[k].variantId, quantity: q, unitCost: cost ?? v[k].cost })),
  });
  await po('nile', 'maadi', [['shirtM', 10]]);                                              // Draft
  const ordered = await po('nile', 'downtown', [['belt', 6], ['socks', 4]]);                // Ordered
  await api.post(`purchase-orders/${ordered.id}/submit`);
  const partial = await po('fabrics', 'downtown', [['shirtS', 10], ['trousersM', 5]]);      // Partially received, part paid
  const partialLines = (await api.post<PoDto>(`purchase-orders/${partial.id}/submit`)).lines;
  await api.post(`purchase-orders/${partial.id}/receipts`, {
    id: randomUUID(), note: null,
    lines: [
      { lineId: partialLines.find(l => l.variantId === v.shirtS.variantId)!.id, quantity: 10, unitCost: v.shirtS.cost },
      { lineId: partialLines.find(l => l.variantId === v.trousersM.variantId)!.id, quantity: 3, unitCost: v.trousersM.cost },
    ],
  });
  await api.post(`purchase-orders/${partial.id}/payments`, { id: randomUUID(), amount: 1000, note: null });
  const cancelled = await po('nile', 'downtown', [['shoes', 4]]);                            // Cancelled
  await api.post(`purchase-orders/${cancelled.id}/submit`);
  await api.post(`purchase-orders/${cancelled.id}/cancel`);
  const labels = await api.post<PoDto>('purchase-orders/invoices', {                        // Received, paid
    id: randomUUID(), supplierId: suppliers.orient, storeId: stores.downtown, supplierInvoiceNumber: 'OR-5531', notes: null,
    lines: [
      { variantId: v.shirtM.variantId, quantity: 4, unitCost: v.shirtM.cost },
      { variantId: v.trousersXL.variantId, quantity: 2, unitCost: v.trousersXL.cost },
      { variantId: v.scarf.variantId, quantity: 3, unitCost: v.scarf.cost },
    ],
    priceUpdates: [], supplierItemCodes: [],
  });
  await api.post(`purchase-orders/${labels.id}/payments`, { id: randomUUID(), amount: 4 * 120 + 2 * 250 + 3 * 45, note: null });
  const credit = await po('orient', 'downtown', [['belt', 10]]);                            // Closed short, overpaid: a credit
  const creditLines = (await api.post<PoDto>(`purchase-orders/${credit.id}/submit`)).lines;
  await api.post(`purchase-orders/${credit.id}/payments`, { id: randomUUID(), amount: 1000, note: null });
  await api.post(`purchase-orders/${credit.id}/receipts`, { id: randomUUID(), note: null, lines: [{ lineId: creditLines[0].id, quantity: 4, unitCost: v.belt.cost }] });
  await api.post(`purchase-orders/${credit.id}/close`, { reason: D.text.closeReason });

  // Expenses: a monthly rent (already due this month), a paused weekly cleaning, two one-offs.
  await api.post('expenses/recurring', {
    category: D.expenses.rent, amount: 8000, storeId: stores.downtown, note: D.expenses.rentNote, frequency: 'monthly', startDate: firstOfMonth(), endDate: null,
  });
  const cleaning = await api.post<{ id: string }>('expenses/recurring', {
    category: D.expenses.cleaning, amount: 600, storeId: null, note: null, frequency: 'weekly', startDate: businessDay(3), endDate: null,
  });
  await api.put(`expenses/recurring/${cleaning.id}/active`, { isActive: false });
  await api.post('expenses', { date: businessDay(), amount: 1250, category: D.expenses.electricity, storeId: null, note: null });
  await api.post('expenses', { date: businessDay(), amount: 400, category: D.expenses.packaging, storeId: stores.maadi, note: null });

  // Promotions (after the API sales above, so their totals stay as computed). Only "10% on shirts"
  // runs for now; the summer sale and the fixed shirt offer are switched on later for their shots.
  const iso = (days: number) => new Date(now + days * DAY).toISOString();
  const promo = (body: Record<string, unknown>) => api.post<{ id: string }>('promotions', {
    buyQuantity: 0, getQuantity: 0, categoryIds: [], productIds: [], endsAt: null, ...body,
  });
  const shirts10 = await promo({ name: D.promos.shirts10, type: 'percentage', value: 10, scope: 'products', productIds: [v.shirtS.productId], startsAt: iso(-1), isActive: true });
  const summer = await promo({ name: D.promos.summer, type: 'percentage', value: 10, scope: 'categories', categoryIds: [categories.pants, categories.shoes], startsAt: iso(-1), endsAt: iso(30), isActive: false });
  const shirts20 = await promo({ name: D.promos.shirts20, type: 'fixed', value: 20, scope: 'products', productIds: [v.shirtS.productId], startsAt: iso(-1), isActive: false });
  await promo({ name: D.promos.b2g1, type: 'buyXGetY', value: 0, buyQuantity: 2, getQuantity: 1, scope: 'products', productIds: [v.belt.productId], startsAt: iso(7), endsAt: iso(21), isActive: true });
  await promo({ name: D.promos.eid, type: 'percentage', value: 15, scope: 'all', startsAt: iso(-40), endsAt: iso(-20), isActive: true });

  await api.dispose();
  return {
    owner, manager, cashier, newCashier, stores, categories, v, customers, suppliers,
    po: { partial: partial.id, ordered: ordered.id, labels: labels.id },
    promos: { shirts10: shirts10.id, summer: summer.id, shirts20: shirts20.id },
  };
}

// ---------------------------------------------------------------- the run

for (const lang of ['ar', 'en'] as Lang[]) {
  test(`user guide screenshots (${lang})`, async ({ browser }) => {
    test.setTimeout(50 * 60_000);
    const D = DATA[lang];
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const dir = join(__dirname, '..', '..', '..', 'docs', 'user-guide', 'images', lang);
    mkdirSync(dir, { recursive: true });

    const saved = new Set<string>();
    const failures: string[] = [];

    const S = await test.step('seed the demo business through the API', () => seedBusiness(lang, D));
    const api = await Api.as(S.owner.token);

    const newPage = async (b: Browser, session?: Session): Promise<Page> => {
      const context = await b.newContext({ viewport: VIEWPORT, ignoreHTTPSErrors: true, reducedMotion: 'reduce' });
      const p = await context.newPage();
      if (session) await signInWithStorage(p, session);
      else await p.addInitScript(l => localStorage.setItem('pms_lang', l), lang);
      return p;
    };
    const admin = await newPage(browser, S.owner);

    // ---- capture helpers

    async function settle(p: Page) {
      await p.waitForLoadState('networkidle', { timeout: 10_000 }).catch(() => undefined);
      await p.waitForTimeout(300);
    }
    /** Waits for dialogs to finish fading in (finite animations only) and images to decode. */
    async function still(p: Page) {
      await settle(p);
      await p.evaluate(() => Promise.race([
        Promise.all([
          ...document.getAnimations()
            .filter(a => a.effect?.getTiming().iterations !== Infinity)
            .map(a => a.finished.catch(() => undefined)),
          ...[...document.images].filter(i => !i.complete).map(i => new Promise(r => { i.onload = i.onerror = r; })),
        ]),
        new Promise(resolve => setTimeout(resolve, 2000)),
      ]));
    }
    async function capture(p: Page, files: ShotFile | ShotFile[], opts: { full?: boolean; target?: Locator } = {}) {
      await still(p);
      for (const file of Array.isArray(files) ? files : [files]) {
        const path = join(dir, file);
        if (opts.target) {
          await opts.target.screenshot({ path, type: 'jpeg', quality: JPEG_QUALITY });
        } else if (opts.full) {
          const height = await p.evaluate(() => Math.max(document.documentElement.scrollHeight, document.body.scrollHeight));
          const width = p.viewportSize()?.width ?? VIEWPORT.width;
          await p.screenshot({ path, type: 'jpeg', quality: JPEG_QUALITY, fullPage: true, clip: { x: 0, y: 0, width, height: Math.min(height, MAX_PAGE_HEIGHT) } });
        } else {
          await p.screenshot({ path, type: 'jpeg', quality: JPEG_QUALITY });
        }
        saved.add(file);
      }
    }
    /** One image (or a few of one state) per step; a failure is recorded and the run goes on. */
    async function shot(title: string, body: () => Promise<void>, on: () => Page = () => admin) {
      await test.step(title, async () => {
        try {
          await body();
        } catch (e) {
          const message = (e instanceof Error ? e.message : String(e)).split('\n').slice(0, 3).join(' ');
          failures.push(`${title}: ${message}`);
          console.warn(`[user guide ${lang}] ${title} FAILED: ${message}`);
          // What the page showed when it failed, in the HTML report.
          const body2 = await on().screenshot({ type: 'png' }).catch(() => null);
          if (body2) await test.info().attach(`${lang} ${title} (failed).png`, { body: body2, contentType: 'image/png' });
          await admin.context().setOffline(false).catch(() => undefined);
        }
      });
    }

    // ---- UI helpers

    const modal = (p: Page) => p.locator('.modal-panel');
    const rows = (p: Page) => p.locator('.data-table tbody tr');
    const scanBar = (p: Page) => p.getByPlaceholder(t('pos.scanPlaceholder'));
    async function posScan(p: Page, code: string) {
      await scanBar(p).pressSequentially(code, { delay: 5 });
      await scanBar(p).press('Enter');
    }
    async function openPos(p: Page, store?: string) {
      await p.goto('/pos');
      await settle(p);
      const select = p.locator('.store-select');
      if (store && await select.count()) await select.selectOption({ label: store });
      const clear = p.locator('.void-btn');
      if (await clear.isVisible()) await clear.click();
      await expect(p.locator('.cart-empty')).toBeVisible();
    }
    async function pickCustomer(p: Page, key: CustomerKey) {
      const c = D.customers[key];
      await p.locator('.customer-add').click();
      const picker = p.getByRole('dialog', { name: t('pos.customer.pickTitle') });
      await picker.getByRole('searchbox').fill(c.phone);
      await picker.locator('.result', { hasText: c.name }).click();
      await expect(picker).toHaveCount(0);
      await expect(p.getByTestId('sale-customer')).toContainText(c.name);
    }
    const discountDialog = (p: Page, title: string) => p.getByRole('dialog', { name: title });
    async function lineDiscount(p: Page, key: VariantKey, percent: number, reason: string, apply = true) {
      const line = p.locator('.cart-item').filter({ hasText: S.v[key].sku });
      await line.locator('.discount-btn').click();
      const dialog = discountDialog(p, t('pos.discount.lineTitle', { name: S.v[key].name }));
      await expect(dialog).toBeVisible();
      await dialog.getByRole('radio', { name: t('pos.discount.kinds.percent') }).click();
      await dialog.locator('#discount-value').fill(String(percent));
      await dialog.locator('#discount-reason').fill(reason);
      await expect(dialog.locator('.discount-preview')).toBeVisible();
      if (!apply) return dialog;
      await dialog.getByRole('button', { name: t('pos.discount.apply') }).click();
      await expect(dialog).toHaveCount(0);
      return dialog;
    }
    async function saleDiscount(p: Page, amount: number) {
      await p.locator('.add-order-discount').click();
      const dialog = discountDialog(p, t('pos.discount.orderTitle'));
      await dialog.getByRole('radio', { name: t('pos.discount.kinds.amount') }).click();
      await dialog.locator('#discount-value').fill(String(amount));
      await dialog.getByRole('button', { name: t('pos.discount.apply') }).click();
      await expect(dialog).toHaveCount(0);
    }
    /** Shirt × 2 (10% promotion), trousers × 1 (5% by hand), 20.00 off the sale: 712.50 with 14% tax. */
    async function buildMainCart(p: Page, customer: CustomerKey) {
      await openPos(p, D.stores.downtown);
      await pickCustomer(p, customer);
      await posScan(p, S.v.shirtS.barcode);
      await expect(p.locator('.cart-item')).toHaveCount(1);
      await posScan(p, S.v.shirtS.barcode);
      await posScan(p, S.v.trousersM.barcode);
      await expect(p.locator('.cart-item')).toHaveCount(2);
      await lineDiscount(p, 'trousersM', 5, D.text.lineDiscountReason);
      await saleDiscount(p, 20);
      await expect(p.locator('.cart-totals .grand')).toContainText('712.50');
    }
    const payment = (p: Page) => p.getByRole('dialog', { name: t('pos.payment') });
    const successNumber = async (p: Page) => ((await p.locator('.success-screen .success-order').innerText()).match(/\d+/) ?? [''])[0];
    async function newSale(p: Page) {
      await p.getByRole('button', { name: t('pos.newTransaction') }).click();
      await expect(payment(p)).toHaveCount(0);
    }
    async function latestOrder(customer: CustomerKey, total: number): Promise<OrderSummary | undefined> {
      const list = await api.get<{ items: OrderSummary[] }>(`pos/orders?customerId=${S.customers[customer]}&pageSize=50`);
      return list.items.filter(o => Math.abs(o.totalAmount - total) < 0.005 && o.status !== 'Voided')
        .sort((a, b) => b.transactionDateTime.localeCompare(a.transactionDateTime))[0];
    }
    /** The 712.50 sale (rung up on the POS below; made through the API if that step failed). */
    async function mainSale(customer: CustomerKey, partly: boolean): Promise<OrderSummary> {
      const found = await latestOrder(customer, 712.5);
      if (found && (!partly || found.balanceDue > 0)) return found;
      await api.post('pos/checkout', {
        storeId: S.stores.downtown, customerId: S.customers[customer],
        lines: [{ variantId: S.v.shirtS.variantId, quantity: 2 }, { variantId: S.v.trousersM.variantId, quantity: 1, discount: { kind: 'percent', value: 5, reason: D.text.lineDiscountReason } }],
        orderDiscount: { kind: 'amount', value: 20 },
        payments: partly ? [{ method: 'cash', amount: 500, tenderedAmount: 500 }] : [{ method: 'cash', amount: 712.5, tenderedAmount: 800 }],
        ...(partly ? { payLater: true } : {}),
      });
      return (await latestOrder(customer, 712.5))!;
    }
    async function openSale(p: Page, number: string) {
      await p.goto('/sales');
      await settle(p);
      await p.getByPlaceholder(t('sales.history.searchPlaceholder')).fill('#' + number);
      const row = p.locator('.sale-row').filter({ has: p.locator('.order-no', { hasText: new RegExp(`^\\s*#${number}\\s*$`) }) });
      await expect(row).toHaveCount(1);
      await row.click();
      await expect(p.locator('.sale-detail .detail-totals')).toBeVisible();
    }
    async function settingsSection(p: Page, section: string) {
      await p.goto('/settings');
      await settle(p);
      await p.locator('.settings-nav-item', { hasText: t(`settings.sections.${section}`) }).click();
      await settle(p);
    }
    const inventoryRow = (p: Page, key: VariantKey, store: StoreKey) =>
      rows(p).filter({ hasText: S.v[key].sku }).filter({ hasText: D.stores[store] });
    async function openInventoryFor(p: Page, key: VariantKey) {
      await p.goto('/inventory');
      await settle(p);
      await p.getByRole('textbox', { name: t('common.search') }).fill(S.v[key].sku);
      await settle(p);
    }

    // ======================================================== 01 sign-in (signed out)

    const guest = await newPage(browser);
    await shot('01-sign-in-login', async () => {
      await guest.goto('/login');
      await expect(guest.locator('#email')).toBeVisible();
      await capture(guest, '01-sign-in-login.jpg');
    }, () => guest);
    await shot('01-sign-in-register', async () => {
      await guest.goto('/register');
      await guest.locator('#org').fill(D.text.registerOrg);
      await guest.locator('#fullName').fill(D.text.registerName);
      await guest.locator('#email').fill('owner@elite-clothing.example');
      await guest.locator('#password').fill('Elite-Clothing-2026');
      await guest.locator('#store').fill(D.text.registerStore);
      await guest.locator('#currency').selectOption('EGP');
      await expect(guest.locator('#currency-hint')).toBeVisible();
      await guest.locator('#org').focus();
      await capture(guest, '01-sign-in-register.jpg');
    }, () => guest);
    await shot('01-sign-in-forgot', async () => {
      await guest.goto('/forgot-password');
      await guest.locator('#email').fill(S.owner.email);
      await guest.getByRole('button', { name: t('auth.forgot.submit'), exact: true }).click();
      await expect(guest.getByTestId('forgot-sent')).toBeVisible();
      await capture(guest, ['01-sign-in-forgot-sent.jpg', '01-sign-in-forgot.jpg']);
    }, () => guest);

    // ======================================================== 00 / 02 shell and dashboard

    await shot('00-introduction-shell', async () => {
      await admin.goto('/dashboard');
      await expect(admin.locator('.kpi-card').first()).toBeVisible();
      await capture(admin, '00-introduction-shell.jpg');
    });
    await shot('02-dashboard-today', async () => {
      await admin.goto('/dashboard');
      await admin.getByRole('button', { name: t('reports.periods.today'), exact: true }).click();
      await expect(admin.locator('.store-select')).toBeVisible();
      await expect(admin.getByTestId('dashboard-trend')).toBeVisible();
      await capture(admin, '02-dashboard-today.jpg', { full: true });
    });
    await shot('02-dashboard-low-stock', async () => {
      await admin.goto('/dashboard');
      await expect(admin.getByTestId('low-stock-count')).toBeVisible();
      await capture(admin, '02-dashboard-low-stock.jpg', { target: admin.locator('.alert-card') });
    });

    // ======================================================== 06 / 07 / 08 catalog and stock

    await shot('06-products-list', async () => {
      await admin.goto('/products');
      await expect(admin.getByTestId('below-cost-toggle')).toBeVisible();
      await expect(rows(admin).filter({ hasText: S.v.shirtS.sku }).locator('img.thumb-img')).toHaveAttribute('src', /^blob:/).catch(() => undefined);
      await capture(admin, '06-products-list.jpg', { full: true });
    });
    await shot('06-products-form', async () => {
      await admin.goto('/products');
      await rows(admin).filter({ hasText: S.v.shirtS.sku }).getByRole('button', { name: t('common.edit') }).click();
      await expect(modal(admin).locator('.variant-table tbody tr')).toHaveCount(4);
      await expect(modal(admin).locator('.media-tile img')).toHaveCount(2);
      await capture(admin, '06-products-form.jpg');
    });
    await shot('06-products-matrix', async () => {
      await admin.goto('/products');
      await admin.getByRole('button', { name: t('products.add') }).click();
      const m = modal(admin);
      await m.locator('#product-name').fill(D.products.polo);
      await m.locator('#product-category').selectOption(D.categories.clothes);
      await m.locator('#product-price').fill('250');
      await m.locator('#product-cost').fill('140');
      await m.getByRole('button', { name: t('products.matrix.show') }).click();
      await m.locator('#matrix-axis-0').fill(D.text.matrixSizes);
      await m.locator('#matrix-axis-1').fill(D.text.matrixColors);
      await expect(m.locator('.sku-preview')).toBeVisible();
      await m.locator('.matrix-panel').scrollIntoViewIfNeeded();
      await capture(admin, '06-products-matrix.jpg');
    });
    await shot('07-categories-attributes', async () => {
      await admin.goto('/categories');
      await admin.locator('.cats-item', { hasText: D.categories.clothes }).click();
      await expect(admin.locator('.cats-right-title')).toHaveText(D.categories.clothes);
      await expect(admin.locator('.cats-table-card tbody tr')).toHaveCount(2);
      await capture(admin, '07-categories-attributes.jpg');
    });
    await shot('08-inventory-overview', async () => {
      await admin.goto('/inventory');
      await expect(admin.getByTestId('kpi-low')).toBeVisible();
      await capture(admin, '08-inventory-overview.jpg', { full: true });
    });
    await shot('08-inventory-adjust', async () => {
      await openInventoryFor(admin, 'shirtS');
      await inventoryRow(admin, 'shirtS', 'downtown').getByRole('button', { name: t('inventory.adjust'), exact: true }).click();
      await admin.locator('#adjust-direction').selectOption('remove');
      await admin.locator('#adjust-quantity').fill('3');
      await admin.locator('#adjust-reason').fill(D.text.stockCountReason);
      await capture(admin, '08-inventory-adjust.jpg');
    });
    await shot('08-inventory-transfer', async () => {
      await openInventoryFor(admin, 'shirtL');
      await inventoryRow(admin, 'shirtL', 'downtown').getByRole('button', { name: t('inventory.transfer'), exact: true }).click();
      await admin.locator('#transfer-to').selectOption({ label: D.stores.maadi });
      await admin.locator('#transfer-quantity').fill('5');
      await admin.locator('#transfer-notes').fill(D.text.transferNote);
      await capture(admin, '08-inventory-transfer.jpg');
    });
    await shot('08-inventory-history', async () => {
      await admin.goto('/inventory');
      await settle(admin);
      await admin.getByRole('button', { name: t('inventory.transferHistory'), exact: true }).click();
      const toggle = modal(admin).locator('button[aria-expanded]');
      await expect(toggle).toHaveCount(2);
      await toggle.first().click();
      await expect(toggle.first()).toHaveAttribute('aria-expanded', 'true');
      await capture(admin, '08-inventory-history.jpg');
    });
    await shot('08-inventory-reorder', async () => {
      await openInventoryFor(admin, 'shirtS');
      await inventoryRow(admin, 'shirtS', 'downtown').locator('.reorder-btn').click();
      await admin.locator('#reorder-value').fill('10');
      await capture(admin, '08-inventory-reorder.jpg');
    });

    // ======================================================== 03 POS (the 712.50 sale, a part-paid one, offline)

    let mainNumber = '';
    let partialNumber = '';
    await shot('03-pos-cart / payment / success', async () => {
      await buildMainCart(admin, 'omar');
      await capture(admin, '03-pos-cart.jpg');
      await admin.locator('.pay-btn').click();
      const pay = payment(admin);
      await expect(pay.getByRole('radio', { name: t('sales.payment.cash') })).toHaveAttribute('aria-checked', 'true');
      await pay.locator('.cash-input').fill('800');
      await expect(pay.locator('.change-value')).toContainText('87.50');
      await capture(admin, '03-pos-payment.jpg');
      await pay.locator('.modal-complete').click();
      await expect(admin.locator('.success-screen .success-points')).toBeVisible();
      mainNumber = await successNumber(admin);
      await capture(admin, '03-pos-success.jpg');
      await newSale(admin);
    });
    await shot('03-pos-partial', async () => {
      await buildMainCart(admin, 'noura');
      await admin.locator('.pay-btn').click();
      const pay = payment(admin);
      await pay.locator('.cash-input').fill('500');
      await expect(pay.getByTestId('partial-note').locator('.partial-owed')).toContainText('212.50');
      await capture(admin, '03-pos-partial.jpg');
      await pay.locator('.modal-complete').click();
      await expect(admin.locator('.success-screen')).toBeVisible();
      partialNumber = await successNumber(admin);
      await newSale(admin);
    });
    await shot('03-pos-discount (cashier)', async () => {
      const till = await newPage(browser, S.cashier);
      try {
        await openPos(till);
        await posScan(till, S.v.trousersM.barcode);
        await expect(till.locator('.cart-item')).toHaveCount(1);
        const dialog = await lineDiscount(till, 'trousersM', 5, D.text.lineDiscountReason, false);
        await expect(dialog.getByTestId('discount-limit')).toBeVisible();
        await capture(till, '03-pos-discount.jpg');
        await dialog.getByRole('button', { name: t('common.cancel') }).click();
        await till.locator('.void-btn').click();
      } finally {
        await till.context().close();
      }
    });
    await shot('03-pos-offline / queue', async () => {
      await openPos(admin, D.stores.downtown);
      await admin.waitForTimeout(1500); // the offline copy of the catalog is saved in the background
      await admin.context().setOffline(true);
      await expect(admin.locator('.net-badge')).toBeVisible();
      await admin.locator('.product-tile', { hasText: D.products.belt }).first().click();
      await admin.locator('.pay-btn').click();
      await payment(admin).getByRole('button', { name: t('pos.exact') }).click();
      await payment(admin).locator('.modal-complete').click();
      await expect(admin.locator('.success-screen')).toBeVisible();
      await newSale(admin);
      await expect(admin.locator('.queue-chip')).toBeVisible();
      await expect(admin.locator('.offline-banner')).toBeVisible();
      await capture(admin, '03-pos-offline.jpg');
      await admin.locator('.queue-chip').click();
      await expect(admin.locator('.queue-panel .queue-table tbody tr')).toHaveCount(1);
      await capture(admin, '03-pos-offline-queue.jpg');
      await admin.locator('.queue-panel .modal-close').click();
      await admin.context().setOffline(false);
      await expect(admin.locator('.net-badge')).toHaveCount(0);
      await settle(admin);
      await admin.waitForTimeout(3000); // let the queued sale sync
    });
    await admin.context().setOffline(false);

    // ======================================================== 04 sales history

    await shot('04-sales-detail / void', async () => {
      const sale = mainNumber || (await mainSale('omar', false)).number;
      await openSale(admin, sale);
      await capture(admin, '04-sales-detail.jpg');
      await admin.locator('.void-start').click();
      await admin.locator('#void-reason').fill(D.text.voidReason);
      await expect(admin.locator('.void-warning')).toBeVisible();
      await capture(admin, '04-sales-void.jpg');
      await admin.locator('.sale-detail .modal-footer .btn-secondary').click();
    });
    await shot('04-sales-collect', async () => {
      const sale = partialNumber || (await mainSale('noura', true)).number;
      await openSale(admin, sale);
      await expect(modal(admin).getByTestId('balance-due')).toContainText('212.50');
      await admin.locator('.collect-start').click();
      const form = modal(admin).getByTestId('collect-form');
      await expect(form).toBeVisible();
      await form.getByRole('radio', { name: t('sales.payment.cash') }).click();
      await form.scrollIntoViewIfNeeded();
      await capture(admin, '04-sales-collect.jpg');
    });
    await shot('04-sales-review', async () => {
      await admin.goto('/sales');
      await settle(admin);
      await admin.getByRole('button', { name: t('sales.review.filter') }).click();
      await expect(admin.locator('.sale-row')).toHaveCount(1);
      await admin.locator('.sale-row').first().click();
      await expect(modal(admin).getByTestId('review-banner')).toBeVisible();
      await capture(admin, '04-sales-review.jpg');
    });

    // ======================================================== 05 returns (on the 712.50 sale)

    await shot('05-returns-items / refund / done', async () => {
      const sale = mainNumber || (await mainSale('omar', false)).number;
      await openSale(admin, sale);
      await admin.locator('.return-start').click();
      const wizard = admin.locator('.return-wizard');
      await expect(wizard.locator('.return-lines')).toBeVisible();
      const shirtRow = wizard.locator('.return-lines tbody tr').filter({ hasText: S.v.shirtS.sku });
      await shirtRow.locator('.qty-input input').fill('1');
      await shirtRow.locator('.qty-input input').press('Tab');
      await expect(wizard.locator('.wizard-total')).toContainText(t('returns.wizard.itemsSelected', { count: 1 }));
      await capture(admin, '05-returns-items.jpg');
      await wizard.getByRole('button', { name: t('returns.wizard.continue') }).click();
      await wizard.locator('#rw-reason').selectOption('wrongSize');
      await wizard.locator('#rw-store-back').selectOption({ label: D.stores.downtown });
      await wizard.locator('#rw-note').fill(D.text.returnNote);
      await wizard.locator('.method-pill', { hasText: t('sales.payment.cash') }).click();
      await capture(admin, '05-returns-refund.jpg');
      await wizard.getByRole('button', { name: t('returns.wizard.confirm') }).click();
      await expect(wizard.locator('.return-done')).toBeVisible();
      await capture(admin, '05-returns-done.jpg');
      await wizard.getByRole('button', { name: t('returns.wizard.done') }).click();
    });
    await shot('04-sales-list', async () => {
      await admin.goto('/sales');
      await expect(admin.locator('.sale-row').first()).toBeVisible();
      await expect(admin.getByTestId('needs-review')).toHaveCount(1);
      await capture(admin, '04-sales-list.jpg', { full: true });
    });
    await shot('05-returns-list', async () => {
      await admin.goto('/returns');
      await admin.getByRole('button', { name: t('sales.history.periods.all'), exact: true }).click();
      await expect(admin.locator('.ret-row').first()).toBeVisible();
      await capture(admin, '05-returns-list.jpg');
    });

    // ======================================================== 09 customers

    await shot('09-customers-list', async () => {
      await admin.goto('/customers');
      await expect(admin.locator('.cust-link').first()).toBeVisible();
      await capture(admin, '09-customers-list.jpg', { full: true });
    });
    await shot('09-customers-form', async () => {
      await admin.goto('/customers');
      await admin.getByRole('button', { name: t('customers.add') }).click();
      await admin.locator('#cust-name').fill(D.text.newCustomer);
      await admin.locator('#cust-phone').fill('010 1234 5678');
      await admin.locator('#cust-notes').fill(D.text.newCustomerNotes);
      await capture(admin, '09-customers-form.jpg');
    });
    await shot('09-customers-detail / adjust', async () => {
      await admin.goto(`/customers/${S.customers.yasmin}`);
      await expect(admin.getByTestId('points-balance')).toBeVisible();
      await capture(admin, '09-customers-detail.jpg', { full: true });
      await admin.getByRole('button', { name: t('customers.adjust.button') }).click();
      await admin.locator('#adj-points').fill('200');
      await admin.locator('#adj-note').fill(D.text.goodwill);
      await capture(admin, '09-customers-adjust.jpg');
    });

    // ======================================================== 03 POS with promotions, 12 pricing

    await shot('03-pos-cart-promotion / receipt', async () => {
      await api.put(`promotions/${S.promos.shirts10}/active`, { isActive: false });
      await api.put(`promotions/${S.promos.summer}/active`, { isActive: true });
      await api.put(`promotions/${S.promos.shirts20}/active`, { isActive: true });
      await openPos(admin, D.stores.downtown);
      await posScan(admin, S.v.shirtS.barcode);
      await expect(admin.locator('.cart-item')).toHaveCount(1);
      await posScan(admin, S.v.shirtS.barcode);
      await posScan(admin, S.v.trousersM.barcode);
      await expect(admin.locator('.cart-item .discount-chip')).toHaveCount(2);
      await expect(admin.getByTestId('cart-discount')).toBeVisible();
      await capture(admin, '03-pos-cart-promotion.jpg');
      await admin.locator('.pay-btn').click();
      await payment(admin).getByRole('button', { name: t('pos.exact') }).click();
      await payment(admin).locator('.modal-complete').click();
      // The receipt is printed, not shown (app-receipt is display:none on screen): show it for the picture.
      await admin.addStyleTag({ content: 'app-receipt { display: block !important; }' });
      const receipt = admin.locator('.success-screen .receipt-print');
      await expect(receipt).toContainText('You saved');
      await capture(admin, '03-pos-receipt-promotion.jpg', { target: receipt });
      await newSale(admin);
    });
    await shot('12-pricing-list', async () => {
      await admin.goto('/pricing');
      await expect(admin.locator('.promo-card').first()).toBeVisible();
      await capture(admin, '12-pricing-list.jpg', { full: true });
    });
    await shot('12-pricing-form-percentage', async () => {
      await admin.goto('/pricing');
      await admin.getByRole('button', { name: t('pricing.new') }).first().click();
      const form = admin.locator('.promo-form');
      await form.locator('#promo-name').fill(D.promos.summerForm);
      await form.locator('#promo-type').selectOption('percentage');
      await form.locator('#promo-value').fill('10');
      await form.getByRole('radio', { name: t('pricing.scope.categories') }).click();
      await form.locator('.pick-row', { hasText: D.categories.clothes }).locator('input').check();
      await form.locator('.pick-row', { hasText: D.categories.pants }).locator('input').check();
      await form.locator('#promo-start').fill(businessDay());
      await form.locator('#promo-end').fill(businessDay(14));
      await form.locator('input[name=active]').check();
      await capture(admin, '12-pricing-form-percentage.jpg');
    });
    await shot('12-pricing-form-buyxgety', async () => {
      await admin.goto('/pricing');
      await admin.getByRole('button', { name: t('pricing.new') }).first().click();
      const form = admin.locator('.promo-form');
      await form.locator('#promo-name').fill(D.promos.b2g1Form);
      await form.locator('#promo-type').selectOption('buyXGetY');
      await form.locator('#promo-buy').fill('2');
      await form.locator('#promo-get').fill('1');
      await form.getByRole('radio', { name: t('pricing.scope.products') }).click();
      const search = form.locator('input[name=productQuery]');
      for (const name of [D.products.belt, D.products.socks]) {
        await search.fill(name);
        await form.locator('.pick-btn', { hasText: name }).first().click();
      }
      await expect(form.locator('.chips .chip')).toHaveCount(2);
      await search.fill(D.products.scarf.split(' ')[0]);
      await expect(form.locator('.pick-btn').first()).toBeVisible();
      await capture(admin, '12-pricing-form-buyxgety.jpg');
    });

    // ======================================================== 10 purchases, 11 suppliers

    await shot('10-purchases-list', async () => {
      await admin.goto('/purchases');
      await expect(admin.locator('.po-row').first()).toBeVisible();
      await capture(admin, '10-purchases-list.jpg', { full: true });
    });
    await shot('10-purchases-po-editor', async () => {
      await admin.goto('/purchases/new');
      await settle(admin);
      await admin.locator('#po-supplier').selectOption({ label: D.suppliers.fabrics.name });
      await admin.locator('#po-store').selectOption({ label: D.stores.downtown });
      for (const [key, qty] of [['shirtS', 10], ['trousersM', 5]] as [VariantKey, number][]) {
        await admin.locator('.picker input').fill(S.v[key].sku);
        await admin.locator('.picker-item').first().click();
        await admin.getByLabel(t('purchases.editor.quantityOf', { sku: S.v[key].sku })).fill(String(qty));
        await admin.getByLabel(t('purchases.editor.quantityOf', { sku: S.v[key].sku })).press('Tab');
        await admin.getByLabel(t('purchases.editor.costOf', { sku: S.v[key].sku })).fill(String(S.v[key].cost));
      }
      await expect(admin.locator('.po-totals .grand')).toBeVisible();
      await capture(admin, '10-purchases-po-editor.jpg');
    });
    await shot('10-purchases-invoice-editor', async () => {
      await admin.goto('/purchases/invoice');
      await settle(admin);
      await admin.locator('#po-supplier').selectOption({ label: D.suppliers.fabrics.name });
      await admin.locator('#po-store').selectOption({ label: D.stores.downtown });
      await admin.locator('#po-invoice-number').fill('MF-2026-0519');
      await admin.locator('.scan-box input').fill(S.v.belt.barcode);
      await admin.locator('.scan-box input').press('Enter');
      await expect(rows(admin).first()).toBeVisible();
      await admin.getByLabel(t('purchases.editor.costOf', { sku: S.v.belt.sku })).fill('120');
      await admin.getByLabel(t('purchases.editor.costOf', { sku: S.v.belt.sku })).press('Tab');
      const priceRow = admin.getByTestId(`price-row-${S.v.belt.sku}`);
      await expect(priceRow).toBeVisible();
      await priceRow.locator('label.choice', { has: admin.locator('input[value="suggested"]') }).click();
      await capture(admin, '10-purchases-invoice-editor.jpg');
    });
    await shot('10-purchases-quick-item', async () => {
      await admin.goto('/purchases/invoice');
      await settle(admin);
      await admin.locator('#po-supplier').selectOption({ label: D.suppliers.fabrics.name });
      await admin.locator('#po-store').selectOption({ label: D.stores.downtown });
      await admin.locator('.scan-box input').fill(ean13('622100000099'));
      await admin.locator('.scan-box input').press('Enter');
      const dialog = admin.locator('.quick-product');
      await expect(dialog).toBeVisible();
      await dialog.locator('#qp-name').fill(D.products.trousers);
      await dialog.locator('#qp-category').selectOption({ label: D.categories.pants });
      await dialog.locator('#qp-attr-0').fill('L');
      await dialog.locator('#qp-attr-1').fill(D.colors.navy);
      await dialog.locator('#qp-price').fill('300');
      await dialog.locator('#qp-cost').fill('250');
      // Built from the name and the values (e.g. بنطلون-ميلتون-L-كحلي).
      await expect(dialog.locator('#qp-sku')).toHaveValue(/L/);
      await capture(admin, '10-purchases-quick-item.jpg');
    });
    await shot('10-purchases-import-review', async () => {
      await admin.goto('/purchases/invoice');
      await settle(admin);
      await admin.locator('#po-supplier').selectOption({ label: D.suppliers.fabrics.name });
      await admin.locator('#po-store').selectOption({ label: D.stores.downtown });
      await admin.getByTestId('import-open').click();
      const dialog = admin.getByTestId('import-dialog');
      await expect(dialog).toBeVisible();
      const headers = ['supplierCode', 'barcode', 'sku', 'name', 'quantity', 'unitCost'].map(f => t(`purchases.import.fields.${f}`));
      const file: Cell[][] = [
        headers,
        ['MF-101', null, null, D.products.shirt, 12, 120],                  // by the supplier's own code
        [null, S.v.trousersM.barcode, null, D.products.trousers, 6, 250],   // by barcode
        ['MF-377', null, null, D.products.jacket, 4, 410],                  // not found
        [null, S.v.belt.barcode, null, D.products.belt, 5, 100],            // the same item twice, at two costs
        [null, S.v.belt.barcode, null, D.products.belt, 5, 110],
      ];
      await dialog.getByTestId('import-file').setInputFiles({ name: 'MF-invoice.xlsx', mimeType: XLSX_TYPE, buffer: await xlsxFile(file) });
      await expect(dialog.locator('.preview')).toBeVisible();
      await dialog.getByTestId('import-next').click();
      await expect(dialog.locator('.footer-reason')).toBeVisible();
      await dialog.getByTestId('import-filter-all').click();
      await expect(dialog.locator('[data-testid^="import-conflict-"]').first()).toBeVisible();
      await capture(admin, '10-purchases-import-review.jpg');
    });
    await shot('10-purchases-detail', async () => {
      await admin.goto(`/purchases/${S.po.partial}`);
      await expect(admin.locator('.facts-card')).toBeVisible();
      await capture(admin, '10-purchases-detail.jpg', { full: true });
    });
    await shot('10-purchases-receive-dialog', async () => {
      await admin.goto(`/purchases/${S.po.ordered}`);
      await expect(admin.locator('.facts-card')).toBeVisible();
      await admin.getByRole('button', { name: t('purchases.detail.receive') }).click();
      const panel = admin.locator('.receive-panel');
      await panel.locator('.qty input').first().fill('3');
      await panel.locator('.qty input').first().press('Tab');
      await panel.locator('.cost').nth(1).fill('17');
      await panel.locator('.cost').nth(1).press('Tab');
      await expect(panel.locator('.required')).toBeVisible();
      await admin.locator('#receive-note').fill(D.text.receiveNote);
      await capture(admin, '10-purchases-receive-dialog.jpg');
    });
    await shot('10-purchases-labels', async () => {
      await admin.goto(`/purchases/${S.po.labels}`);
      await expect(admin.locator('.facts-card')).toBeVisible();
      await admin.getByTestId('print-labels').click();
      await expect(admin.locator('.labels-panel .lbl').first()).toBeVisible();
      await capture(admin, '10-purchases-labels.jpg');
    });
    await shot('11-suppliers-list', async () => {
      await admin.goto('/suppliers');
      await expect(admin.locator('.credit')).toBeVisible();
      await capture(admin, '11-suppliers-list.jpg');
    });
    await shot('11-suppliers-form', async () => {
      await admin.goto('/suppliers');
      await admin.getByRole('button', { name: t('suppliers.add') }).click();
      const s = D.text.newSupplier;
      await admin.locator('#sup-name').fill(s.name);
      await admin.locator('#sup-contact').fill(s.contact);
      await admin.locator('#sup-phone').fill(s.phone);
      await admin.locator('#sup-email').fill(s.email);
      await admin.locator('#sup-address').fill(s.address);
      await admin.locator('#sup-notes').fill(s.notes);
      await capture(admin, '11-suppliers-form.jpg');
    });

    // ======================================================== 13 reports, 14 expenses

    async function reportTab(tab: string, period?: string) {
      await admin.goto('/reports');
      await settle(admin);
      if (tab !== 'sales') await admin.getByRole('tab', { name: t(`reports.tabs.${tab}`) }).click();
      if (period) await admin.getByRole('button', { name: t(`reports.periods.${period}`), exact: true }).click();
      await settle(admin);
    }
    await shot('13-reports-sales', async () => {
      await reportTab('sales', 'thisMonth');
      await expect(admin.locator('.stat-strip')).toBeVisible();
      await expect(admin.getByTestId('outstanding-balance')).toBeVisible();
      await capture(admin, '13-reports-sales.jpg', { full: true });
    });
    await shot('13-reports-cashiers', async () => {
      await reportTab('cashiers', 'today');
      await expect(admin.getByTestId('cashier-rows').locator('tbody tr').first()).toBeVisible();
      const karim = admin.getByTestId('cashier-rows').locator(`tbody tr[data-cashier="${D.staff.cashier}"]`);
      await karim.getByRole('button', { name: D.staff.cashier }).click();
      await expect(admin.getByTestId('cashier-details')).toBeVisible();
      await capture(admin, '13-reports-cashiers.jpg', { full: true });
    });
    await shot('13-reports-profit', async () => {
      await reportTab('profit', 'thisMonth');
      await expect(admin.getByTestId('profit-statement')).toBeVisible();
      await capture(admin, '13-reports-profit.jpg', { full: true });
    });
    await shot('13-reports-stock', async () => {
      await reportTab('inventory');
      await expect(admin.getByTestId('stock-valuation')).toBeVisible();
      await expect(admin.getByTestId('slow-movers')).toBeVisible();
      await capture(admin, '13-reports-stock.jpg', { full: true });
    });
    await shot('14-expenses-list', async () => {
      await admin.goto('/expenses');
      await expect(admin.locator('.exp-row').first()).toBeVisible();
      await capture(admin, '14-expenses-list.jpg');
    });
    await shot('14-expenses-recurring', async () => {
      await admin.goto('/expenses');
      await admin.getByRole('tab', { name: t('expenses.tabs.recurring') }).click();
      await expect(admin.locator('.rec-row')).toHaveCount(2);
      await capture(admin, '14-expenses-recurring.jpg');
    });
    await shot('14-expenses-add-recurring', async () => {
      await admin.goto('/expenses');
      await admin.getByRole('tab', { name: t('expenses.tabs.recurring') }).click();
      await admin.getByRole('button', { name: t('expenses.recurring.add') }).click();
      await admin.locator('#rec-category').fill(D.expenses.rent);
      await admin.locator('#rec-amount').fill('6500');
      await admin.locator('#rec-frequency').selectOption('monthly');
      await admin.locator('#rec-start').fill(businessDay(10));
      await admin.locator('#rec-store').selectOption({ label: D.stores.maadi });
      await capture(admin, '14-expenses-add-recurring.jpg');
    });

    // ======================================================== 15 stores, 16 users, 17 settings

    await shot('15-stores-list', async () => {
      await admin.goto('/stores');
      await expect(rows(admin).filter({ hasText: D.stores.jeddah })).toHaveCount(1);
      await capture(admin, '15-stores-list.jpg');
    });
    await shot('15-stores-edit', async () => {
      await admin.goto('/stores');
      await rows(admin).filter({ hasText: D.stores.downtown }).getByRole('button', { name: t('common.edit') }).click();
      await expect(admin.locator('#store-name')).toHaveValue(D.stores.downtown);
      await capture(admin, '15-stores-edit.jpg');
    });
    await shot('16-users-list', async () => {
      await admin.goto('/users');
      await expect(rows(admin).filter({ hasText: D.staff.newCashier })).toHaveCount(1);
      await capture(admin, '16-users-list.jpg');
    });
    await shot('16-users-add', async () => {
      await admin.goto('/users');
      await admin.getByRole('button', { name: t('users.add') }).click();
      const dialog = modal(admin);
      await dialog.locator('.role-option:has(input[value="Cashier"])').click();
      await dialog.locator('#user-name').fill(D.staff.newUser);
      await dialog.locator('#user-email').fill('laila@elite-clothing.example');
      await dialog.locator('#user-password').fill('Welcome-2026');
      await dialog.locator('.reveal').click();
      await dialog.locator('#user-store').selectOption({ label: D.stores.maadi });
      await dialog.locator('#user-language').selectOption({ label: t(`language.${lang}`) });
      await expect(dialog.locator('li.granted').first()).toBeVisible();
      await capture(admin, '16-users-add.jpg');
    });
    await shot('16-users-reset', async () => {
      await admin.goto('/users');
      await rows(admin).filter({ hasText: D.staff.cashier }).locator('.row-btn', { hasText: t('users.actions.reset') }).click();
      await admin.locator('#reset-password').fill('Reset-Karim-2026');
      await capture(admin, '16-users-reset.jpg');
    });
    await shot('17-settings-general', async () => {
      await settingsSection(admin, 'general');
      await expect(admin.locator('#business-name')).toHaveValue(D.org);
      await admin.locator('#save-business').click();
      await expect(admin.getByText(t('settings.general.businessSaved'))).toBeVisible();
      await capture(admin, '17-settings-general.jpg');
    });
    await shot('17-settings-taxes', async () => {
      await settingsSection(admin, 'taxes');
      await expect(admin.locator('#tax-rate')).toHaveValue(String(TAX_RATE));
      await admin.locator('.settings-section').getByRole('button', { name: t('common.save'), exact: true }).click();
      await expect(admin.getByText(t('settings.taxes.saved'))).toBeVisible();
      await capture(admin, '17-settings-taxes.jpg');
    });
    await shot('17-settings-loyalty', async () => {
      await settingsSection(admin, 'loyalty');
      await expect(admin.locator('#loy-amount')).toBeVisible();
      await capture(admin, '17-settings-loyalty.jpg', { full: true });
    });
    await shot('17-settings-receipts', async () => {
      await settingsSection(admin, 'receipts');
      await expect(admin.getByTestId('preview-header')).toHaveText(D.text.receiptHeader);
      await capture(admin, '17-settings-receipts.jpg', { full: true });
    });

    // ======================================================== 01 the new cashier's first sign-in

    await shot('01-sign-in-temporary-password / change-password', async () => {
      await guest.goto('/login');
      await guest.locator('#email').fill(S.newCashier.email);
      await guest.locator('#password').fill(S.newCashier.password);
      await guest.getByRole('button', { name: t('auth.login.submit'), exact: true }).click();
      await expect(guest).toHaveURL(/\/change-password$/);
      await expect(guest.getByRole('heading', { name: t('auth.changePassword.temporaryTitle') })).toBeVisible();
      await capture(guest, '01-sign-in-temporary-password.jpg');
      await guest.locator('#current-password').fill(S.newCashier.password);
      await guest.locator('#new-password').fill('Youssef-Own-2026');
      await guest.locator('#confirm-password').fill('Youssef-Own-2026');
      await capture(guest, '01-sign-in-change-password.jpg');
    }, () => guest);

    await guest.context().close();
    await admin.context().close();
    await api.dispose();

    const missing = ALL_SHOTS.filter(f => !saved.has(f));
    expect(missing, `missing ${lang} screenshots:\n${failures.join('\n')}`).toEqual([]);
  });
}
