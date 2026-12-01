import { test, expect, Page } from './api-test';
import { mkdir } from 'node:fs/promises';
let session: { accessToken: string; refreshToken: string } | null = null;
test.beforeEach(async ({ page }) => {
  session = null;
  page.on('response', async (response) => {
    if (response.url().endsWith('/api/v1/auth/login') && response.ok()) {
      const body = await response.json();
      session = body.viewModel ?? body;
    }
  });
});
test.afterEach(async ({ page }) => {
  if (session) {
    await page.request
      .post('/api/v1/auth/logout', {
        headers: { Authorization: `Bearer ${session.accessToken}` },
        data: { refreshToken: session.refreshToken },
      })
      .catch(() => {});
    session = null;
  }
});
async function login(page: Page) {
  await page.goto('/login');
  await page.getByLabel('رقم الشركة', { exact: true }).fill('1');
  await page
    .getByLabel('اسم المستخدم', { exact: true })
    .fill(process.env['ERP_E2E_USERNAME'] ?? '');
  await page.getByLabel('كلمة المرور', { exact: true }).fill(process.env['ERP_E2E_PASSWORD'] ?? '');
  await page.getByRole('button', { name: 'تسجيل الدخول', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'كل حركة، في مكانها.' })).toBeVisible();
  await expect(page.getByText('جارٍ تحميل بيانات التشغيل…')).toHaveCount(0);
}
test('anonymous deep link goes to Arabic login and invalid form stays local', async ({ page }) => {
  await page.goto('/shipments/1');
  await expect(page).toHaveURL(/\/login\?returnUrl=/);
  await expect(page.getByRole('heading', { name: 'تسجيل الدخول', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'تسجيل الدخول', exact: true }).click();
  await expect(page.getByText('أدخل رقم شركة صحيح واسم المستخدم وكلمة المرور.')).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await page.screenshot({ path: 'screenshots/login-desktop.png', fullPage: true });
});
test('real admin reads dashboard, searches shipments, reads history and logs out', async ({
  page,
}) => {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  await login(page);
  await expect(page.locator('.metrics')).toBeVisible();
  await mkdir('screenshots', { recursive: true });
  await page.screenshot({ path: 'screenshots/dashboard-desktop.png', fullPage: true });
  await page.getByRole('link', { name: 'الشحنات', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'الشحنات', exact: true })).toBeVisible();
  await expect(page.locator('tbody tr').first()).toBeVisible();
  const first = page.locator('tbody a.tracking').first();
  await expect(first).toBeVisible();
  const tracking = await first.innerText();
  await page.getByRole('textbox', { name: 'بحث الشحنات' }).fill(tracking);
  await page.getByRole('button', { name: 'بحث', exact: true }).click();
  await expect(page.locator('tbody a.tracking')).toHaveCount(1);
  await page.locator('tbody a.tracking').first().click();
  await expect(page.getByRole('heading', { name: tracking, exact: true })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'سجل رحلة الشحنة' })).toBeVisible();
  await page.getByRole('link', { name: 'ملفي الشخصي', exact: true }).click();
  await page.getByLabel('كلمة المرور الحالية', { exact: true }).fill('not-real-current');
  await page.getByLabel('كلمة المرور الجديدة', { exact: true }).fill('StrongTestValue1!');
  await page.getByLabel('تأكيد كلمة المرور الجديدة', { exact: true }).fill('DifferentTestValue1!');
  await page.getByRole('button', { name: 'تغيير كلمة المرور', exact: true }).click();
  await expect(page.getByText('كلمة المرور الجديدة وتأكيدها غير متطابقين.')).toBeVisible();
  expect(
    await page.evaluate(() => ({ local: localStorage.length, session: sessionStorage.length })),
  ).toEqual({ local: 0, session: 0 });
  await page.getByRole('button', { name: 'تسجيل الخروج', exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
  expect(errors).toEqual([]);
});
test('mobile layout has usable navigation without horizontal page overflow', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await login(page);
  await expect(page.getByRole('button', { name: 'القائمة الرئيسية', exact: true })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.screenshot({ path: 'screenshots/dashboard-mobile.png', fullPage: true });
  await page.getByRole('button', { name: 'القائمة الرئيسية', exact: true }).click();
  await page.getByRole('link', { name: 'الشحنات', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'الشحنات', exact: true })).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  await page.getByRole('button', { name: 'تسجيل الخروج', exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
});
test('server-side lack of permissions hides shipment navigation and report metrics', async ({
  page,
}) => {
  session = null;
  await page.route('**/api/v1/auth/login', (r) =>
    r.fulfill({ json: { accessToken: 'mock', refreshToken: 'mock', expiresInSeconds: 900 } }),
  );
  await page.route('**/api/v1/auth/me', (r) =>
    r.fulfill({
      json: {
        userId: 3,
        companyId: 1,
        username: 'restricted',
        permissions: [],
        branchAccess: null,
      },
    }),
  );
  await page.goto('/login');
  await page.getByLabel('اسم المستخدم', { exact: true }).fill('restricted');
  await page.getByLabel('كلمة المرور', { exact: true }).fill('mock');
  await page.getByRole('button', { name: 'تسجيل الدخول', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'لوحة التقارير غير متاحة لحسابك' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'الشحنات', exact: true })).toHaveCount(0);
  session = null;
});
