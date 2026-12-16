import { Locator, Page, expect, test } from '@playwright/test';
import { API_URL, Session, apiContext, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { modal, rows } from './support/ui';

/**
 * Product images are served only to signed-in users of the owning tenant, so the app loads them
 * with the user's token and shows them as blob: URLs. An image uploaded through the product form
 * shows in the form's gallery, the catalog list and the POS grid — and the raw URL is refused
 * without a token (401) and to another tenant (404).
 */

const MEDIA_ORIGIN = new URL(API_URL).origin;

// 1×1 PNG — enough for the browser to decode and give the image a natural size.
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==', 'base64');

const product = 'قميص مصوَّر';
const sku = `IMG-${Date.now().toString(36)}`;

/** The image was fetched with the token (blob: URL) and actually decoded. */
async function expectLoadedBlob(image: Locator) {
  await expect(image).toHaveAttribute('src', /^blob:/);
  await expect.poll(() => image.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth)).toBeGreaterThan(0);
}

async function storedImageUrl(session: Session): Promise<string> {
  const api = await apiContext(session.token);
  const list = await (await api.get(`product?search=${sku}`)).json() as { data: { items: { imageUrl?: string }[] } };
  await api.dispose();
  const url = list.data.items[0]?.imageUrl;
  expect(url, 'product has a primary image').toBeTruthy();
  return url!;
}

test.describe.serial('Protected product images', () => {
  let page: Page;
  let session: Session;

  test.beforeAll(async ({ browser }) => {
    session = await registerTenant({ lang: 'ar' });
    await seedCatalog(session, { category: 'ملابس', product, sku });
    page = await browser.newPage();
    await signInWithStorage(page, session);
  });

  test.afterAll(async () => { await page.close(); });

  test('an uploaded image shows in the product form and the catalog list', async () => {
    await page.goto('/products');
    const row = rows(page).filter({ hasText: product });
    await row.getByRole('button', { name: tr('ar', 'common.edit') }).click();

    await modal(page).locator('input[type="file"]').setInputFiles({ name: 'shirt.png', mimeType: 'image/png', buffer: PNG });
    await expectLoadedBlob(modal(page).locator('.media-tile img'));

    await page.reload();
    await expectLoadedBlob(rows(page).filter({ hasText: product }).locator('img.thumb-img'));
  });

  test('the image shows on the POS tile', async () => {
    await page.goto('/pos');
    const tile = page.locator('.product-tile').filter({ hasText: product });
    await expectLoadedBlob(tile.locator('img.tile-thumb'));
  });

  test('the raw image URL needs a token and the owning tenant', async ({ playwright }) => {
    const url = await storedImageUrl(session);
    const fetchWith = async (token?: string) => {
      const ctx = await playwright.request.newContext({
        baseURL: MEDIA_ORIGIN, ignoreHTTPSErrors: true,
        extraHTTPHeaders: token ? { Authorization: `Bearer ${token}` } : {},
      });
      const status = (await ctx.get(url)).status();
      await ctx.dispose();
      return status;
    };

    expect(await fetchWith()).toBe(401);
    expect(await fetchWith((await registerTenant({ lang: 'en' })).token)).toBe(404);
    expect(await fetchWith(session.token)).toBe(200);
  });
});
