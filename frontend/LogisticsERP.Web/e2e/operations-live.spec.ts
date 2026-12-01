async function capture(page: import('@playwright/test').Page, path: string) {
  await page.evaluate(() => {
    if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
    window.scrollTo(0, 0);
  });
  await page.screenshot({ path, fullPage: true, animations: 'disabled' });
}
async function selectId(page: import('@playwright/test').Page, label: string, id: number) {
  const select = page.getByLabel(label, { exact: true });
  const option = select.locator('option[value$=": ' + id + '"]');
  await option.waitFor({ state: 'attached' });
  await select.selectOption((await option.getAttribute('value'))!);
}
import { test, expect, openNavigationSections } from './api-test';
test.skip(
  process.env['ERP_OPERATIONS_TESTMODE'] !== 'YES',
  'Only the explicitly isolated workflow harness may run this test.',
);
test('complete shipping, delivery, collection and cash handover workflow on isolated SQL', async ({
  page,
  request,
}) => {
  const companyId = Number(process.env['ERP_OP_COMPANY']),
    username = process.env['ERP_OP_USERNAME'],
    password = process.env['ERP_OP_PASSWORD'];
  const login = await request.post('/api/v1/auth/login', {
    data: { companyId, username, password },
  });
  expect(login.status()).toBe(200);
  const tokens = await login.json(),
    headers = { Authorization: `Bearer ${tokens.accessToken}` };
  try {
    const readiness = await request.get('/api/v1/system/database-readiness', { headers });
    expect((await readiness.json()).database).toBe('LogisticsERP_UpgradeValidation');
    const branchResponse = await request.post('/api/v1/core/branches', {
      headers,
      data: { branchCode: 'UI', name: 'فرع اختبار الواجهة' },
    });
    expect(branchResponse.status()).toBe(201);
    const branch = (await branchResponse.json()).branchId;
    const wh = await request.post(`/api/v1/core/branches/${branch}/warehouses`, {
      headers,
      data: { warehouseCode: 'UI', name: 'مخزن اختبار الواجهة', isDefault: true },
    });
    expect(wh.status()).toBe(201);
    const warehouse = (await wh.json()).warehouseId;
    const merchantResponse = await request.post('/api/v1/parties/merchants', {
      headers,
      data: { code: 'UI', name: 'تاجر اختبار الواجهة' },
    });
    expect(merchantResponse.status()).toBe(201);
    const merchant = (await merchantResponse.json()).id;
    const links = await request.get(`/api/v1/parties/merchants/${merchant}/branches`, { headers });
    expect(
      (
        await request.put(`/api/v1/parties/merchants/${merchant}/branches`, {
          headers: { ...headers, 'If-Match': links.headers()['etag'] },
          data: { items: [{ branchId: branch, isDefault: true, isActive: true }] },
        })
      ).status(),
    ).toBe(200);
    const gov = Number(process.env['ERP_OP_GOV']),
      area = Number(process.env['ERP_OP_AREA']);
    expect(
      (
        await request.post(`/api/v1/pricing/merchants/${merchant}`, {
          headers,
          data: {
            governorateId: gov,
            areaId: area,
            fee: 35,
            effectiveFrom: new Date(Date.now() - 86400000).toISOString(),
          },
        })
      ).status(),
    ).toBe(201);
    await page.goto('/login');
    await page.getByLabel('رقم الشركة', { exact: true }).fill(String(companyId));
    await page.getByLabel('اسم المستخدم', { exact: true }).fill(username!);
    await page.getByLabel('كلمة المرور', { exact: true }).fill(password!);
    await page.getByRole('button', { name: 'تسجيل الدخول', exact: true }).click();await openNavigationSections(page);
    await expect(page.getByRole('heading', { name: 'كل حركة، في مكانها.' })).toBeVisible();
    await page.getByRole('link', { name: 'إنشاء شحنة', exact: true }).click();
    await page.getByLabel('التاجر', { exact: true }).selectOption({ label: 'تاجر اختبار الواجهة' });
    await page
      .getByLabel('فرع الاستلام', { exact: true })
      .selectOption({ label: 'فرع اختبار الواجهة' });
    await selectId(page, 'المحافظة', gov);
    await selectId(page, 'المنطقة', area);
    await page.getByLabel('اسم المستلم', { exact: true }).fill('عميل اختبار الواجهة');
    await page.getByLabel('هاتف المستلم', { exact: true }).fill('01000000000');
    await page.getByLabel('العنوان', { exact: true }).fill('عنوان الاختبار');
    await page.getByLabel('قيمة البضاعة', { exact: true }).fill('200');
    await capture(page, 'screenshots/shipment-create.png');
    await page.getByRole('button', { name: 'إنشاء الشحنة', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'تم إنشاء الشحنة بنجاح' })).toBeVisible();
    const ships = await request.get('/api/v1/shipments', { headers });
    const first = (await ships.json()).items[0];
    const secondResponse = await request.post('/api/v1/shipments', {
      headers,
      data: {
        merchantId: merchant,
        branchId: branch,
        governorateId: gov,
        areaId: area,
        customerName: 'عميل ثان',
        customerMobile: '01000000000',
        customerAddress: 'العنوان',
        orderAmount: 100,
        itemCount: 1,
      },
    });
    expect(secondResponse.status()).toBe(201);
    const second = (await secondResponse.json()).shipment;
    await page.getByRole('link', { name: 'استلام الشحنات', exact: true }).first().click();
    await page
      .getByLabel('المخزن', { exact: true })
      .selectOption({ label: 'مخزن اختبار الواجهة · فرع ' + branch + ' · افتراضي' });
    for (const ship of [first, second]) {
      await page.getByLabel('رقم التتبع أو مسح الباركود', { exact: true }).fill(ship.trackingNo);
      await page.getByRole('button', { name: 'إضافة للقائمة', exact: true }).click();
      await expect(page.locator('tbody')).toContainText(ship.trackingNo);
    }
    // Change the second shipment after the UI captured its version.
    const detail = await request.get(`/api/v1/shipments/${second.id}`, { headers });
    expect(
      (
        await request.patch(`/api/v1/shipments/${second.id}/receive`, {
          headers: { ...headers, 'If-Match': detail.headers()['etag'] },
          data: { warehouseId: warehouse },
        })
      ).status(),
    ).toBe(200);
    await page.getByRole('button', { name: 'تأكيد الاستلام', exact: true }).click();
    await expect(page.locator('tbody').getByText('تم الاستلام', { exact: true })).toHaveCount(2);
    await expect(page.locator('tbody').getByText('لم تُستلم', { exact: true })).toHaveCount(1);
    await capture(page, 'screenshots/receiving-partial.png');
    // A third shipment is not yet received; the same sort batch must accept the first and reject it.
    const thirdResponse = await request.post('/api/v1/shipments', {
      headers,
      data: {
        merchantId: merchant,
        branchId: branch,
        governorateId: gov,
        areaId: area,
        customerName: 'عميل ثالث',
        customerMobile: '01000000000',
        customerAddress: 'العنوان',
        orderAmount: 100,
        itemCount: 1,
      },
    });
    const third = (await thirdResponse.json()).shipment;
    await page.setViewportSize({ width: 390, height: 844 });
    await page.getByRole('button', { name: 'القائمة الرئيسية', exact: true }).click();
    await page.getByRole('link', { name: 'فرز الشحنات', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'فرز الشحنات', exact: true })).toBeVisible();
    await page
      .getByLabel('المخزن', { exact: true })
      .selectOption({ label: 'مخزن اختبار الواجهة · فرع ' + branch + ' · افتراضي' });
    for (const ship of [first, third]) {
      await page.getByLabel('رقم التتبع أو مسح الباركود', { exact: true }).fill(ship.trackingNo);
      await page.getByRole('button', { name: 'إضافة للقائمة', exact: true }).click();
      await expect(page.locator('tbody')).toContainText(ship.trackingNo);
    }
    await page.getByRole('button', { name: 'تنفيذ الفرز', exact: true }).click();
    await expect(page.locator('tbody').getByText('تم الفرز', { exact: true })).toHaveCount(2);
    await expect(page.getByText('الشحنة لم تُستلم بعد', { exact: true })).toBeVisible();
    await expect(page.getByText('لم تُفرز', { exact: true })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    await capture(page, 'screenshots/sorting-mobile.png');
    await page.setViewportSize({ width: 1440, height: 1000 });
    await capture(page, 'screenshots/sorting-partial.png');
    expect(
      (await (await request.get(`/api/v1/shipments/${first.id}`, { headers })).json()).status,
    ).toBe('SORTED');
    expect(
      (await (await request.get(`/api/v1/shipments/${third.id}`, { headers })).json()).status,
    ).toBe('CREATED');
    const parties: Record<string, number> = {};
    for (const type of ['couriers', 'agents']) {
      const created = await request.post(`/api/v1/parties/${type}`, {
        headers,
        data: {
          code: 'DELIVERY',
          name: type === 'couriers' ? 'مندوب اختبار' : 'وكيل اختبار',
          ...(type === 'couriers' ? { branchId: branch } : {}),
        },
      });
      expect(created.status()).toBe(201);
      const id = (await created.json()).id;
      parties[type] = id;
      if (type === 'agents') {
        const links = await request.get(`/api/v1/parties/agents/${id}/branches`, { headers });
        expect(
          (
            await request.put(`/api/v1/parties/agents/${id}/branches`, {
              headers: { ...headers, 'If-Match': links.headers()['etag'] },
              data: { items: [{ branchId: branch, isActive: true }] },
            })
          ).status(),
        ).toBe(200);
      }
      const coverage = await request.get(`/api/v1/parties/${type}/${id}/coverage`, { headers });
      expect(
        (
          await request.put(`/api/v1/parties/${type}/${id}/coverage`, {
            headers: { ...headers, 'If-Match': coverage.headers()['etag'] },
            data: { items: [{ governorateId: gov, areaId: area, isActive: true }] },
          })
        ).status(),
      ).toBe(200);
      expect(
        (
          await request.post(`/api/v1/pricing/${type}${type === 'agents' ? '/' + id : ''}`, {
            headers,
            data: {
              governorateId: gov,
              areaId: area,
              fee: type === 'couriers' ? 7 : 12,
              effectiveFrom: new Date(Date.now() - 86400000).toISOString(),
            },
          })
        ).status(),
      ).toBe(201);
    }
    await page.getByRole('link', { name: 'توصيل الشحنات', exact: true }).click();
    await expect(
      page.getByRole('heading', { name: 'الإسناد والتوصيل', exact: true }),
    ).toBeVisible();
    await page.getByRole('link', { name: 'إسناد عدة شحنات', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'الإسناد الجماعي', exact: true })).toBeVisible();
    const governorates = (
      await (await request.get('/api/v1/core/governorates?pageSize=100', { headers })).json()
    ).items;
    const otherGov = governorates.find((g: { governorateId: number }) => g.governorateId !== gov);
    if (otherGov) {
      await selectId(page, 'محافظة الشحنات', otherGov.governorateId);
      await page.getByRole('button', { name: 'بحث الشحنات', exact: true }).click();
      await expect(page.getByLabel('قائمة اختيار الشحنات')).toContainText('لا توجد شحنات مطابقة');
    }
    await selectId(page, 'محافظة الشحنات', gov);
    await selectId(page, 'منطقة الشحنات', area);
    await selectId(page, 'تاجر الشحنات', merchant);
    await page.getByRole('button', { name: 'بحث الشحنات', exact: true }).click();
    await page.getByLabel('اختيار الشحنة ' + first.trackingNo, { exact: true }).check();
    await page.getByLabel('اختيار الشحنة ' + third.trackingNo, { exact: true }).check();
    await capture(page, 'screenshots/assignment-multiselect.png');
    await page.getByRole('button', { name: 'إضافة الشحنات المختارة', exact: true }).click();
    await expect(
      page.getByLabel('تنفيذ الشحنة ' + first.trackingNo, { exact: true }),
    ).toBeEnabled();
    await selectId(page, 'المندوب أو الوكيل', parties['couriers']);
    await page.getByRole('button', { name: 'إسناد الشحنات المختارة', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('1 شحنة مكتملة، 1 شحنة تحتاج مراجعة');
    await capture(page, 'screenshots/bulk-assignment.png');
    await page.getByRole('link', { name: 'الشاشة الفردية والسجل', exact: true }).click();
    await expect(
      page.getByRole('heading', { name: 'الإسناد والتوصيل', exact: true }),
    ).toBeVisible();
    await expect(page.getByLabel('رقم تتبع الشحنة')).toBeEditable();
    await page.getByLabel('رقم تتبع الشحنة').fill(first.trackingNo);
    await expect(page.getByLabel('رقم تتبع الشحنة')).toHaveValue(first.trackingNo);
    await expect(page.getByRole('button', { name: 'قراءة الشحنة', exact: true })).toBeEnabled();
    await page.getByRole('button', { name: 'قراءة الشحنة', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'تأكيد تسليم العهدة', exact: true }),
    ).toBeEnabled();
    await expect(page.locator('.assignment-summary')).toContainText('7');
    await page
      .getByLabel('سبب إلغاء الإسناد قبل تسليم العهدة')
      .fill('اختبار تغيير الطرف قبل العهدة');
    await page.getByRole('button', { name: 'إلغاء الإسناد', exact: true }).click();
    await expect(page.locator('.badge.large')).toHaveText('تم الفرز');
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('AGENT');
    await selectId(page, 'المندوب أو الوكيل', parties['agents']);
    await page.getByRole('button', { name: 'تأكيد الإسناد', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'تأكيد تسليم العهدة', exact: true }),
    ).toBeEnabled();
    await expect(page.locator('.assignment-summary')).toContainText('12');
    await capture(page, 'screenshots/delivery-assignment.png');
    await page.getByRole('button', { name: 'تأكيد تسليم العهدة', exact: true }).click();
    const dispatch = page.getByRole('button', { name: 'تسجيل الخروج للتسليم', exact: true });
    await expect(dispatch).toBeEnabled();
    await dispatch.click();
    await expect(page.locator('.badge.large')).toHaveText('خرجت للتسليم');
    await expect(page.getByLabel('نتيجة المحاولة')).toBeEnabled();
    const save = page.getByRole('button', { name: 'حفظ محاولة التوصيل', exact: true });
    await page.getByLabel('نتيجة المحاولة').selectOption('RESCHEDULE');
    await expect(page.getByLabel('نتيجة المحاولة')).toHaveValue('RESCHEDULE');
    await expect(page.getByLabel('موعد إعادة التوصيل')).toBeVisible();
    await page.getByLabel('تفاصيل المحاولة').fill('العميل طلب موعدًا آخر');
    const future = new Date(Date.now() + 86400000);
    const local = new Date(future.getTime() - future.getTimezoneOffset() * 60000)
      .toISOString()
      .slice(0, 16);
    await page.getByLabel('موعد إعادة التوصيل').fill(local);
    await expect(save).toBeEnabled();
    await save.click();
    await expect(dispatch).toBeEnabled();
    await capture(page, 'screenshots/delivery-rescheduled.png');
    await dispatch.click();
    await expect(page.locator('.badge.large')).toHaveText('خرجت للتسليم');
    await expect(page.getByLabel('نتيجة المحاولة')).toBeEnabled();
    await page.getByLabel('نتيجة المحاولة').selectOption('DELIVERED');
    await page.getByLabel('اسم المستلم الفعلي').fill('مستلم الاختبار');
    await expect(save).toBeEnabled();
    await save.click();
    await expect(page.getByRole('status').filter({ hasText: 'تم تسجيل محاولة' })).toBeVisible();
    await expect(dispatch).toBeDisabled();
    expect(
      (await (await request.get(`/api/v1/shipments/${first.id}`, { headers })).json()).status,
    ).toBe('DELIVERED');
    const attempts = await (
      await request.get(`/api/v1/shipments/${first.id}/delivery-attempts`, { headers })
    ).json();
    expect(attempts).toHaveLength(2);
    expect(attempts[0].resultCode).toBe('RESCHEDULE');
    expect(attempts[1].receiverName).toBe('مستلم الاختبار');
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    await capture(page, 'screenshots/delivery-mobile.png');
    await page.setViewportSize({ width: 1440, height: 1000 });
    const secondDetail = await request.get(`/api/v1/shipments/${second.id}`, { headers });
    expect(
      (
        await request.post('/api/v1/sorting/batches', {
          headers,
          data: {
            warehouseId: warehouse,
            items: [{ shipmentId: second.id, eTag: secondDetail.headers()['etag'] }],
          },
        })
      ).status(),
    ).toBe(201);
    await page.getByLabel('رقم تتبع الشحنة').fill(second.trackingNo);
    await page.getByRole('button', { name: 'قراءة الشحنة', exact: true }).click();
    await expect(page.locator('.badge.large')).toHaveText('تم الفرز');
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('COURIER');
    await selectId(page, 'المندوب أو الوكيل', parties['couriers']);
    await page.getByRole('button', { name: 'تأكيد الإسناد', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'تأكيد تسليم العهدة', exact: true }),
    ).toBeEnabled();
    await page.getByRole('button', { name: 'تأكيد تسليم العهدة', exact: true }).click();
    await expect(dispatch).toBeEnabled();
    await dispatch.click();
    await expect(page.locator('.badge.large')).toHaveText('خرجت للتسليم');
    await expect(page.getByLabel('نتيجة المحاولة')).toBeEnabled();
    await page.getByLabel('نتيجة المحاولة').selectOption('CUSTOMER_REFUSED');
    await page.getByLabel('تفاصيل المحاولة').fill('العميل رفض الاستلام');
    await expect(save).toBeEnabled();
    await save.click();
    await expect(dispatch).toBeDisabled();
    await expect(page.locator('.badge.large')).toHaveText('رفض العميل');
    expect(
      (await (await request.get(`/api/v1/shipments/${second.id}`, { headers })).json()).status,
    ).toBe('CUSTOMER_REFUSED');
    await page.getByRole('link', { name: 'تحصيل الشحنات', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'تحصيل الشحنات', exact: true })).toBeVisible();
    await page.getByLabel('رقم تتبع الشحنة').fill(first.trackingNo);
    await page.getByRole('button', { name: 'قراءة الشحنة', exact: true }).click();
    const collect = page.getByRole('button', { name: 'تسجيل تحصيل البضاعة', exact: true });
    await expect(collect).toBeEnabled();
    await page.getByLabel('مبلغ تحصيل البضاعة').fill('201');
    await collect.click();
    await expect(page.getByRole('alert')).toContainText('لا يتجاوز الرصيد');
    // Commit collection, but lose its response; the retained request ID must prevent a second posting.
    const collectionRequests: string[] = [];
    page.on('request', (r) => {
      if (r.method() === 'POST' && r.url().endsWith(`/shipments/${first.id}/collections`))
        collectionRequests.push(r.postDataJSON().requestId);
    });
    const collectionPath = `**/api/v1/shipments/${first.id}/collections`;
    await page.route(collectionPath, async (route) => {
      if (route.request().method() !== 'POST') {
        await route.continue();
        return;
      }
      const response = await route.fetch();
      expect(response.status()).toBe(201);
      await route.fulfill({ status: 503, contentType: 'application/json', body: '{}' });
    });
    await page.getByLabel('مبلغ تحصيل البضاعة').fill('80');
    await collect.click();
    await expect(
      page.getByRole('button', { name: 'التحقق من نتيجة التحصيل', exact: true }),
    ).toBeEnabled();
    await expect(collect).toBeDisabled();
    await page.unroute(collectionPath);
    await page.getByRole('button', { name: 'التحقق من نتيجة التحصيل', exact: true }).click();
    await expect(collect).toBeEnabled();
    expect(collectionRequests).toHaveLength(2);
    expect(collectionRequests[0]).toBe(collectionRequests[1]);
    let cash = await (
      await request.get(`/api/v1/shipments/${first.id}/collections`, { headers })
    ).json();
    expect(cash.collections).toHaveLength(1);
    expect(cash.collectedAmount).toBe(80);
    await page.getByLabel('مبلغ تحصيل البضاعة').fill('120');
    await collect.click();
    await expect(collect).toBeDisabled();
    await expect(page.getByRole('status').filter({ hasText: 'تم تسجيل التحصيل' })).toBeVisible();
    await expect(page.getByLabel('مبلغ تحصيل رسوم الشحن')).toBeEnabled();
    await page.getByLabel('مبلغ تحصيل رسوم الشحن').fill('35');
    await page.getByRole('button', { name: 'تسجيل تحصيل رسوم الشحن', exact: true }).click();
    await expect(page.getByLabel('مبلغ تحصيل رسوم الشحن')).toHaveValue('');
    cash = await (
      await request.get(`/api/v1/shipments/${first.id}/collections`, { headers })
    ).json();
    expect(cash.collectedAmount).toBe(200);
    expect(cash.remainingAmount).toBe(0);
    expect(cash.collections).toHaveLength(2);
    const charge = await (
      await request.get(`/api/v1/shipments/${first.id}/shipping-fees`, { headers })
    ).json();
    expect(charge.customerCollected).toBe(35);
    await capture(page, 'screenshots/cash-collections.png');
    await page.getByRole('link', { name: 'العهدة النقدية', exact: true }).first().click();
    await expect(page.getByRole('heading', { name: 'العهدة النقدية', exact: true })).toBeVisible();
    await page.getByLabel('رقم تتبع الشحنة لإضافة التحصيلات').fill(first.trackingNo);
    await page.getByRole('button', { name: 'إضافة التحصيلات', exact: true }).click();
    const firstCollection = cash.collections.find((c: { amount: number }) => c.amount === 80);
    await expect(
      page.getByLabel('مبلغ بند GOODS-' + firstCollection.id, { exact: true }),
    ).toHaveValue('80.00');
    await page.getByLabel('مبلغ بند GOODS-' + firstCollection.id, { exact: true }).fill('30');
    await page.getByRole('button', { name: 'إنشاء مسودة العهدة', exact: true }).click();
    const submit = page.getByRole('button', { name: 'تقديم العهدة للاستلام', exact: true });
    await expect(submit).toBeEnabled();
    let list = await (await request.get('/api/v1/cash-handovers', { headers })).json();
    const handover = list.items[0];
    expect(handover.expectedAmount).toBe(185);
    // A second operator submitted the document after this UI captured its version.
    const handoverDetail = await request.get(`/api/v1/cash-handovers/${handover.id}`, { headers });
    expect(
      (
        await request.patch(`/api/v1/cash-handovers/${handover.id}/submit`, {
          headers: { ...headers, 'If-Match': handoverDetail.headers()['etag'] },
        })
      ).status(),
    ).toBe(200);
    await submit.click();
    await expect(page.getByRole('alert')).toContainText('البيانات اتغيّرت');
    await expect(submit).toBeDisabled();
    await page.getByRole('button', { name: 'تحديث العهدة', exact: true }).click();
    await expect(page.getByLabel('المبلغ المستلم فعليًا')).toBeEnabled();
    await page.getByLabel('المبلغ المستلم فعليًا').fill('184');
    await page.getByRole('button', { name: 'تأكيد استلام العهدة', exact: true }).click();
    await expect(page.getByRole('alert')).toContainText('يطابق المبلغ المتوقع');
    await page.getByLabel('المبلغ المستلم فعليًا').fill('185');
    await page.getByRole('button', { name: 'تأكيد استلام العهدة', exact: true }).click();
    await expect(page.getByRole('status').filter({ hasText: 'تم تأكيد استلام' })).toBeVisible();
    let done = await (
      await request.get(`/api/v1/cash-handovers/${handover.id}`, { headers })
    ).json();
    expect(done.handover.status).toBe('CONFIRMED');
    expect(done.handover.confirmedAmount).toBe(185);
    expect(done.shippingFeeLines).toHaveLength(1);
    cash = await (
      await request.get(`/api/v1/shipments/${first.id}/collections`, { headers })
    ).json();
    expect(
      cash.collections.find((c: { id: number }) => c.id === firstCollection.id).availableAmount,
    ).toBe(50);
    await page.getByLabel('رقم تتبع الشحنة لإضافة التحصيلات').fill(first.trackingNo);
    await page.getByRole('button', { name: 'إضافة التحصيلات', exact: true }).click();
    await expect(
      page.getByLabel('مبلغ بند GOODS-' + firstCollection.id, { exact: true }),
    ).toHaveValue('50.00');
    await page.getByRole('button', { name: 'إنشاء مسودة العهدة', exact: true }).click();
    await expect(submit).toBeEnabled();
    await submit.click();
    await expect(page.getByLabel('المبلغ المستلم فعليًا')).toBeEnabled();
    await page.getByLabel('المبلغ المستلم فعليًا').fill('50');
    await page.getByRole('button', { name: 'تأكيد استلام العهدة', exact: true }).click();
    await expect(page.getByRole('status').filter({ hasText: 'تم تأكيد استلام' })).toBeVisible();
    cash = await (
      await request.get(`/api/v1/shipments/${first.id}/collections`, { headers })
    ).json();
    expect(
      cash.collections.every((c: { availableAmount: number }) => c.availableAmount === 0),
    ).toBe(true);
    await capture(page, 'screenshots/cash-handovers.png');
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    await capture(page, 'screenshots/cash-handovers-mobile.png');
    await page.setViewportSize({ width: 1440, height: 1000 });
    const bulkShips: any[] = [];
    for (let i = 0; i < 2; i++) {
      const created = await request.post('/api/v1/shipments', {
        headers,
        data: {
          merchantId: merchant,
          branchId: branch,
          governorateId: gov,
          areaId: area,
          customerName: 'عميل جماعي ' + i,
          customerMobile: '01000000000',
          customerAddress: 'عنوان الجماعي',
          orderAmount: 100,
          itemCount: 1,
        },
      });
      expect(created.status()).toBe(201);
      const ship = (await created.json()).shipment;
      const write = async (path: string, data?: unknown) => {
        const current = await request.get(`/api/v1/shipments/${ship.id}`, { headers });
        return request.patch(`/api/v1/shipments/${ship.id}/${path}`, {
          headers: { ...headers, 'If-Match': current.headers()['etag'] },
          ...(data ? { data } : {}),
        });
      };
      expect((await write('receive', { warehouseId: warehouse })).status()).toBe(200);
      let current = await request.get(`/api/v1/shipments/${ship.id}`, { headers });
      expect(
        (
          await request.post('/api/v1/sorting/batches', {
            headers,
            data: {
              warehouseId: warehouse,
              items: [{ shipmentId: ship.id, eTag: current.headers()['etag'] }],
            },
          })
        ).status(),
      ).toBe(201);
      current = await request.get(`/api/v1/shipments/${ship.id}`, { headers });
      const assigned = await request.post(`/api/v1/shipments/${ship.id}/assignment`, {
        headers: { ...headers, 'If-Match': current.headers()['etag'] },
        data: { assigneeType: 'AGENT', assigneeId: parties['agents'] },
      });
      expect(assigned.status()).toBe(201);
      expect(
        (await write(`assignment/${(await assigned.json()).assignment.id}/confirm`)).status(),
      ).toBe(200);
      expect((await write('out-for-delivery')).status()).toBe(200);
      current = await request.get(`/api/v1/shipments/${ship.id}`, { headers });
      expect(
        (
          await request.post(`/api/v1/shipments/${ship.id}/delivery-attempts`, {
            headers: { ...headers, 'If-Match': current.headers()['etag'] },
            data: { resultCode: 'DELIVERED', receiverName: 'مستلم جماعي' },
          })
        ).status(),
      ).toBe(201);
      bulkShips.push(ship);
    }
    await page.getByRole('link', { name: 'تحصيل الشحنات', exact: true }).first().click();
    await page.getByRole('link', { name: 'تحصيل عدة شحنات', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'التحصيل الجماعي', exact: true })).toBeVisible();
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)')
      .fill([...bulkShips.map((s) => s.trackingNo), third.trackingNo].join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    for (const [i, s] of bulkShips.entries()) {
      await expect(page.getByLabel('تحصيل البضاعة ' + s.trackingNo, { exact: true })).toBeEnabled();
      await page.getByLabel('تحصيل البضاعة ' + s.trackingNo, { exact: true }).fill(i ? '60' : '50');
      await page.getByLabel('تحصيل الشحن ' + s.trackingNo, { exact: true }).fill(i ? '15' : '35');
    }
    await page.getByLabel('تحصيل البضاعة ' + third.trackingNo, { exact: true }).fill('10');
    const lostPath = `**/api/v1/shipments/${bulkShips[0].id}/collections`;
    let originalKey = '';
    let replayKey = '';
    await page.route(lostPath, async (route) => {
      if (route.request().method() !== 'POST') {
        await route.continue();
        return;
      }
      originalKey = route.request().postDataJSON().requestId;
      const result = await route.fetch();
      expect(result.status()).toBe(201);
      await route.fulfill({ status: 503, body: '{}', contentType: 'application/json' });
    });
    await page.getByRole('button', { name: 'تسجيل التحصيلات المختارة', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'التحقق من التحصيلات غير المؤكدة', exact: true }),
    ).toBeEnabled();
    expect(
      (
        await (
          await request.get(`/api/v1/shipments/${bulkShips[1].id}/collections`, { headers })
        ).json()
      ).collectedAmount,
    ).toBe(60);
    await page.unroute(lostPath);
    page.on('request', (r) => {
      if (r.method() === 'POST' && r.url().endsWith(`/shipments/${bulkShips[0].id}/collections`))
        replayKey = r.postDataJSON().requestId;
    });
    await page
      .getByRole('button', { name: 'التحقق من التحصيلات غير المؤكدة', exact: true })
      .click();
    await expect(
      page.getByRole('button', { name: 'تسجيل التحصيلات المختارة', exact: true }),
    ).toBeEnabled();
    expect(replayKey).toBe(originalKey);
    await page.getByLabel('تنفيذ الشحنة ' + third.trackingNo, { exact: true }).uncheck();
    await page.getByRole('button', { name: 'تسجيل التحصيلات المختارة', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'تسجيل التحصيلات المختارة', exact: true }),
    ).toBeEnabled();
    for (const s of bulkShips) {
      const result = await (
        await request.get(`/api/v1/shipments/${s.id}/collections`, { headers })
      ).json();
      expect(result.collections).toHaveLength(1);
    }
    await capture(page, 'screenshots/bulk-collections.png');
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    await capture(page, 'screenshots/bulk-collections-mobile.png');
    await page.setViewportSize({ width: 1440, height: 1000 });
    await page.getByRole('link', { name: 'العهدة النقدية', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'العهدة النقدية', exact: true })).toBeVisible();
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)')
      .fill([...bulkShips.map((s) => s.trackingNo), third.trackingNo].join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    await expect(
      page.getByRole('button', { name: 'إنشاء مسودة العهدة', exact: true }),
    ).toBeEnabled();
    await page.getByRole('button', { name: 'إنشاء مسودة العهدة', exact: true }).click();
    await expect(submit).toBeEnabled();
    await submit.click();
    await expect(page.getByLabel('المبلغ المستلم فعليًا')).toBeEnabled();
    await page.getByLabel('المبلغ المستلم فعليًا').fill('160');
    await page.getByRole('button', { name: 'تأكيد استلام العهدة', exact: true }).click();
    await expect(page.getByRole('status').filter({ hasText: 'تم تأكيد استلام' })).toBeVisible();
    list = await (await request.get('/api/v1/cash-handovers', { headers })).json();
    expect(list.items[0].expectedAmount).toBe(160);
    expect(list.items[0].status).toBe('CONFIRMED');
    await capture(page, 'screenshots/bulk-handover.png');
    await page.getByRole('link', { name: 'المرتجعات', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'المرتجعات', exact: true })).toBeVisible();
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)')
      .fill([second.trackingNo, third.trackingNo].join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    const returnExecute = page.getByRole('button', { name: 'تنفيذ إجراء المرتجعات', exact: true });
    const clickReturn = async () => {
      const label = (await page
        .getByLabel('الإجراء المطلوب', { exact: true })
        .locator('option:checked')
        .textContent())!.trim();
      const response = page.waitForResponse(
        (r) =>
          ['POST', 'PATCH'].includes(r.request().method()) &&
          (r.url().includes('/returns') || r.url().includes('/post-delivery-returns')),
      );
      await returnExecute.click();
      await response;
      await expect(page.getByRole('status').filter({ hasText: 'انتهى الإجراء' })).toContainText(
        label,
      );
    };
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel(/تفاصيل الإجراء/).fill('العميل رفض البضاعة');
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await expect(page.getByRole('status').filter({ hasText: 'انتهى الإجراء' })).toContainText(
      '1 شحنة ناجحة، 1 شحنة تحتاج مراجعة',
    );
    await page.getByLabel('معالجة مرتجع ' + third.trackingNo, { exact: true }).uncheck();
    const runReturn = async (action: string, accepted = 1) => {
      await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption(action);
      await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
      await clickReturn();
      await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
      await expect(page.getByRole('status').filter({ hasText: 'انتهى الإجراء' })).toContainText(
        accepted + ' شحنة ناجحة',
      );
    };
    await runReturn('APPROVE');
    await runReturn('START');
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('RECEIVE');
    await selectId(page, 'مخزن استلام المرتجعات', warehouse);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('COMPLETE');
    await selectId(page, 'التاجر المستلم للمرتجعات', merchant);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    expect(
      (await (await request.get(`/api/v1/shipments/${second.id}`, { headers })).json()).status,
    ).toBe('RETURNED_TO_MERCHANT');
    const ordinary = await (
      await request.get(`/api/v1/shipments/${second.id}/returns`, { headers })
    ).json();
    expect(ordinary.at(-1).status).toBe('COMPLETED');
    const refusedFees = await (
      await request.get(`/api/v1/shipments/${second.id}/shipping-fees`, { headers })
    ).json();
    expect(refusedFees.merchantCharged).toBe(35);
    expect(refusedFees.holderShare).toBe(7);
    await capture(page, 'screenshots/returns-before-delivery.png');
    await page.getByLabel('مسار المرتجع', { exact: true }).selectOption('post');
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)')
      .fill(bulkShips.map((s) => s.trackingNo).join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel(/تفاصيل الإجراء/).fill('العميل طلب إرجاع البضاعة بعد التسليم');
    await runReturn('REQUEST', 2);
    await page.getByLabel('معالجة مرتجع ' + bulkShips[0].trackingNo, { exact: true }).uncheck();
    await runReturn('REJECT', 1);
    await runReturn('REQUEST', 1);
    await page.getByLabel('معالجة مرتجع ' + bulkShips[0].trackingNo, { exact: true }).check();
    await runReturn('APPROVE', 2);
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('ASSIGN');
    await page.getByLabel('طرف التقاط المرتجع', { exact: true }).selectOption('AGENT');
    await selectId(page, 'المندوب أو الوكيل للالتقاط', parties['agents']);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel('معالجة مرتجع ' + bulkShips[1].trackingNo, { exact: true }).uncheck();
    await runReturn('CANCEL_PICKUP', 1);
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('ASSIGN');
    await selectId(page, 'المندوب أو الوكيل للالتقاط', parties['agents']);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel('معالجة مرتجع ' + bulkShips[1].trackingNo, { exact: true }).check();
    await runReturn('PICKUP', 2);
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('RECEIVE');
    await selectId(page, 'مخزن استلام المرتجعات', warehouse);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('COMPLETE');
    await selectId(page, 'التاجر المستلم للمرتجعات', merchant);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('REFUND');
    for (const [i, s] of bulkShips.entries()) {
      await page
        .getByLabel('مبلغ رد البضاعة ' + s.trackingNo, { exact: true })
        .fill(i ? '60' : '50');
      await page
        .getByLabel('مرجع رد البضاعة ' + s.trackingNo, { exact: true })
        .fill('UI-REFUND-' + s.id);
    }
    const post0 = (
      await (
        await request.get(`/api/v1/shipments/${bulkShips[0].id}/post-delivery-returns`, { headers })
      ).json()
    ).at(-1);
    const refundPath = `**/api/v1/shipments/${bulkShips[0].id}/post-delivery-returns/${post0.id}/refund`;
    let refundKey = '',
      refundReplay = '';
    await page.route(refundPath, async (route) => {
      refundKey = route.request().postDataJSON().requestId;
      const result = await route.fetch();
      expect(result.status()).toBe(200);
      await route.fulfill({ status: 503, contentType: 'application/json', body: '{}' });
    });
    await clickReturn();
    const resolveRefund = page.getByRole('button', {
      name: 'التحقق من رد المبالغ غير المؤكد',
      exact: true,
    });
    await expect(resolveRefund).toBeEnabled();
    await expect(returnExecute).toBeDisabled();
    await page.unroute(refundPath);
    page.on('request', (r) => {
      if (r.method() === 'PATCH' && r.url().endsWith(`/post-delivery-returns/${post0.id}/refund`))
        refundReplay = r.postDataJSON().requestId;
    });
    await resolveRefund.click();
    await expect(page.getByLabel('الإجراء المطلوب', { exact: true })).toBeEnabled();
    expect(refundReplay).toBe(refundKey);
    for (const [i, s] of bulkShips.entries()) {
      const records = await (
        await request.get(`/api/v1/shipments/${s.id}/post-delivery-returns`, { headers })
      ).json();
      const last = records.at(-1);
      expect(last.status).toBe('CLOSED');
      expect(last.refund.amount).toBe(i ? 60 : 50);
      expect(last.refund.reference).toBe('UI-REFUND-' + s.id);
      expect(last.history.filter((h: { action: string }) => h.action === 'REFUND')).toHaveLength(1);
      const fees = await (
        await request.get(`/api/v1/shipments/${s.id}/shipping-fees`, { headers })
      ).json();
      expect(fees.feeDue).toBe(35);
      expect(fees.holderShare).toBe(12);
    }
    await capture(page, 'screenshots/returns-refunded.png');
    await page.setViewportSize({ width: 390, height: 844 });
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(
      true,
    );
    await capture(page, 'screenshots/returns-mobile.png');
    await page.setViewportSize({ width: 1440, height: 1000 });
    const prepare = async (path: string, data?: unknown) => {
      const current = await request.get(`/api/v1/shipments/${third.id}`, { headers });
      return request.patch(`/api/v1/shipments/${third.id}/${path}`, {
        headers: { ...headers, 'If-Match': current.headers()['etag'] },
        ...(data ? { data } : {}),
      });
    };
    expect((await prepare('receive', { warehouseId: warehouse })).status()).toBe(200);
    let thirdCurrent = await request.get(`/api/v1/shipments/${third.id}`, { headers });
    expect(
      (
        await request.post('/api/v1/sorting/batches', {
          headers,
          data: {
            warehouseId: warehouse,
            items: [{ shipmentId: third.id, eTag: thirdCurrent.headers()['etag'] }],
          },
        })
      ).status(),
    ).toBe(201);
    thirdCurrent = await request.get(`/api/v1/shipments/${third.id}`, { headers });
    const thirdAssigned = await request.post(`/api/v1/shipments/${third.id}/assignment`, {
      headers: { ...headers, 'If-Match': thirdCurrent.headers()['etag'] },
      data: { assigneeType: 'AGENT', assigneeId: parties['agents'] },
    });
    expect(thirdAssigned.status()).toBe(201);
    expect(
      (await prepare(`assignment/${(await thirdAssigned.json()).assignment.id}/confirm`)).status(),
    ).toBe(200);
    expect((await prepare('out-for-delivery')).status()).toBe(200);
    thirdCurrent = await request.get(`/api/v1/shipments/${third.id}`, { headers });
    expect(
      (
        await request.post(`/api/v1/shipments/${third.id}/delivery-attempts`, {
          headers: { ...headers, 'If-Match': thirdCurrent.headers()['etag'] },
          data: { resultCode: 'DELIVERED', receiverName: 'عميل بدون تحصيل' },
        })
      ).status(),
    ).toBe(201);
    await page.getByLabel('مسار المرتجع', { exact: true }).selectOption('normal');
    await page.getByLabel('مسار المرتجع', { exact: true }).selectOption('post');
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)')
      .fill([first.trackingNo, third.trackingNo].join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    await expect(page.getByLabel('الإجراء المطلوب')).toBeEnabled();
    await page.getByLabel(/تفاصيل الإجراء/).fill('إلغاء طلب العميل ثم طلبه من جديد');
    await runReturn('REQUEST', 2);
    await runReturn('CANCEL', 2);
    await runReturn('REQUEST', 2);
    await runReturn('APPROVE', 2);
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('ASSIGN');
    await page.getByLabel('طرف التقاط المرتجع', { exact: true }).selectOption('COURIER');
    await selectId(page, 'المندوب أو الوكيل للالتقاط', parties['couriers']);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب')).toBeEnabled();
    await runReturn('PICKUP', 2);
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('RECEIVE');
    await selectId(page, 'مخزن استلام المرتجعات', warehouse);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب')).toBeEnabled();
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('COMPLETE');
    await selectId(page, 'التاجر المستلم للمرتجعات', merchant);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب')).toBeEnabled();
    const zeroReturns = await (
      await request.get(`/api/v1/shipments/${third.id}/post-delivery-returns`, { headers })
    ).json();
    expect(zeroReturns.at(-1).status).toBe('CLOSED');
    expect(zeroReturns.at(-1).refund).toBeFalsy();
    await page.getByLabel('الإجراء المطلوب', { exact: true }).selectOption('REFUND');
    await page.getByLabel('طريقة رد قيمة البضاعة', { exact: true }).selectOption('BANK_TRANSFER');
    await page.getByLabel('مبلغ رد البضاعة ' + first.trackingNo, { exact: true }).fill('200');
    await page
      .getByLabel('مرجع رد البضاعة ' + first.trackingNo, { exact: true })
      .fill('BANK-UI-' + first.id);
    await clickReturn();
    await expect(page.getByLabel('الإجراء المطلوب')).toBeEnabled();
    const bankReturns = await (
      await request.get(`/api/v1/shipments/${first.id}/post-delivery-returns`, { headers })
    ).json();
    expect(bankReturns.at(-1).refund.method).toBe('BANK_TRANSFER');
    expect(bankReturns.at(-1).refund.amount).toBe(200);
    expect(
      bankReturns.at(-1).history.filter((h: { action: string }) => h.action === 'REFUND'),
    ).toHaveLength(1);
    await expect(returnExecute).toBeDisabled();
    await page.getByRole('button', { name: 'السجل', exact: true }).first().click();
    await capture(page, 'screenshots/returns-bank-refund-history.png');
    // Financial writes run only after the isolated database guard above.
    const accounts = await (
      await request.get('/api/v1/finance/accounts?pageSize=100', { headers })
    ).json();
    const agentAccount = accounts.items.find(
      (a: { agentId: number; partyType: string }) =>
        a.partyType === 'AGENT' && a.agentId === parties['agents'],
    );
    expect(agentAccount).toBeTruthy();
    const accountDetails = await (
      await request.get('/api/v1/finance/accounts/' + agentAccount.id, { headers })
    ).json();
    const sourceIds: number[] = [
      ...new Set<number>(
        accountDetails.availableSources
          .filter((s: { sourceType: string }) => s.sourceType === 'HOLDER')
          .map((s: { shipmentId: number }) => s.shipmentId),
      ),
    ];
    expect(sourceIds.length).toBeGreaterThanOrEqual(2);
    const sourceShips = [];
    for (const id of sourceIds.slice(0, 2))
      sourceShips.push(await (await request.get('/api/v1/shipments/' + id, { headers })).json());
    const notEligibleResponse = await request.post('/api/v1/shipments', {
      headers,
      data: {
        branchId: branch,
        merchantId: merchant,
        governorateId: gov,
        areaId: area,
        customerName: 'شحنة بدون مستحق',
        customerMobile: '01000000000',
        customerAddress: 'عنوان الاختبار',
        orderAmount: 100,
        itemCount: 1,
      },
    });
    expect(notEligibleResponse.status()).toBe(201);
    const notEligible = (await notEligibleResponse.json()).shipment;
    await page.getByRole('link', { name: 'التسويات', exact: true }).click();
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('AGENT');
    await selectId(page, 'الحساب', agentAccount.id);
    await expect(
      page.getByRole('button', { name: 'تحديث الحساب والسجلات', exact: true }),
    ).toBeEnabled();
    await page.getByLabel('من تاريخ', { exact: true }).fill('2026-01-01');
    await page.getByLabel('إلى تاريخ', { exact: true }).fill('2027-01-01');
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)', { exact: true })
      .fill([...sourceShips.map((s) => s.trackingNo), notEligible.trackingNo].join('\n'));
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    const settlementButton = page.getByRole('button', {
      name: 'إنشاء تسويات المختار',
      exact: true,
    });
    await expect(settlementButton).toBeEnabled();
    await settlementButton.click();
    await expect(
      page.getByRole('status').filter({ hasText: 'انتهى إنشاء التسويات' }),
    ).toContainText('2 ناجحة، 1 تحتاج مراجعة');
    let settlements = (
      await (await request.get('/api/v1/finance/settlements?pageSize=100', { headers })).json()
    ).items.filter((s: { accountId: number }) => s.accountId === agentAccount.id);
    expect(settlements).toHaveLength(2);
    await page.getByRole('button', { name: 'فلترة السجل بالشحنات', exact: true }).click();
    await expect(
      page.getByRole('heading', { name: 'شحنات فلترة السجل', exact: true }),
    ).toBeVisible();
    await page
      .getByLabel('أرقام التتبع (رقم في كل سطر)', { exact: true })
      .fill(sourceShips[0].trackingNo);
    await page.getByRole('button', { name: 'إضافة أرقام التتبع', exact: true }).click();
    await expect(page.getByLabel(/^معالجة سجل /)).toHaveCount(1);
    await page.getByRole('button', { name: 'عرض كل سجلات الحساب', exact: true }).click();
    await expect(page.getByLabel(/^معالجة سجل /)).toHaveCount(2);
    for (const s of settlements) {
      const v = await (
        await request.get('/api/v1/finance/settlements/' + s.id, { headers })
      ).json();
      expect(new Set(v.lines.map((l: { shipmentId: number }) => l.shipmentId)).size).toBe(1);
      await page.getByLabel('معالجة سجل ' + s.id, { exact: true }).check();
    }
    const financialAction = page.getByLabel('الإجراء المالي', { exact: true });
    const financialExecute = page.getByRole('button', {
      name: 'تنفيذ الإجراء على المختار',
      exact: true,
    });
    const actFinance = async (action: string) => {
      await financialAction.selectOption(action);
      await page.getByLabel('سبب أو إثبات الإجراء', { exact: true }).fill('UI finance ' + action);
      const label = (await financialAction.locator('option:checked').textContent())!.trim();
      await financialExecute.click();
      await expect(
        page.getByRole('status').filter({ hasText: 'انتهى الإجراء المالي' }),
      ).toContainText(label);
      await expect(financialAction).toBeEnabled();
    };
    await actFinance('approve');
    await expect(
      page.getByRole('status').filter({ hasText: 'انتهى الإجراء المالي' }),
    ).toContainText('2 ناجحة، 0');
    const amounts: number[] = [];
    for (const [i, s] of settlements.entries()) {
      const v = await (
        await request.get('/api/v1/finance/settlements/' + s.id, { headers })
      ).json();
      const amount = i === 0 ? v.netAmount / 2 : v.netAmount;
      amounts.push(amount);
      await page.getByLabel('معالجة سجل ' + s.id, { exact: true }).check();
      await page.getByLabel('مبلغ دفع ' + s.id, { exact: true }).fill(String(amount));
    }
    await page.getByLabel('طريقة الدفع', { exact: true }).selectOption('BANK_TRANSFER');
    await page.getByLabel('مرجع الدفع', { exact: true }).fill('UI-BANK-BULK');
    let droppedPayment = false;
    await page.route('**/api/v1/finance/payments', async (route) => {
      if (route.request().method() === 'POST' && !droppedPayment) {
        const response = await route.fetch();
        expect(response.status()).toBe(201);
        droppedPayment = true;
        await route.fulfill({
          status: 503,
          contentType: 'application/problem+json',
          body: '{"title":"Injected lost response after commit"}',
        });
      } else await route.continue();
    });
    await page.getByRole('button', { name: 'إنشاء مسودة دفع للمختار', exact: true }).click();
    const resolvePayment = page.getByRole('button', {
      name: 'التحقق من الطلبات غير المؤكدة',
      exact: true,
    });
    await expect(resolvePayment).toBeEnabled();
    await resolvePayment.click();
    await expect(resolvePayment).toHaveCount(0);
    await page.unroute('**/api/v1/finance/payments');
    let payments = (
      await (await request.get('/api/v1/finance/payments?pageSize=100', { headers })).json()
    ).items.filter((p: { accountId: number }) => p.accountId === agentAccount.id);
    expect(payments).toHaveLength(1);
    expect(payments[0].amount).toBe(amounts.reduce((n, a) => n + a, 0));
    await capture(page, 'screenshots/settlements-reserved.png');
    await page.getByRole('link', { name: 'المدفوعات', exact: true }).first().click();
    await expect(page.getByRole('heading', { name: 'المدفوعات', exact: true })).toBeVisible();
    await expect(page.getByLabel('نوع الطرف', { exact: true })).toBeEnabled();
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('AGENT');
    await selectId(page, 'الحساب', agentAccount.id);
    await page.getByLabel('معالجة سجل ' + payments[0].id, { exact: true }).check();
    await actFinance('confirm');
    for (const [i, s] of settlements.entries())
      expect(
        (await (await request.get('/api/v1/finance/settlements/' + s.id, { headers })).json())
          .status,
      ).toBe(i === 0 ? 'PARTIALLY_PAID' : 'PAID');
    await page.getByRole('button', { name: 'التفاصيل', exact: true }).first().click();
    await capture(page, 'screenshots/payments-confirmed.png');
    await page.getByLabel('معالجة سجل ' + payments[0].id, { exact: true }).check();
    await actFinance('reverse');
    for (const s of settlements)
      expect(
        (await (await request.get('/api/v1/finance/settlements/' + s.id, { headers })).json())
          .status,
      ).toBe('APPROVED');
    await page.getByRole('link', { name: 'التسويات', exact: true }).first().click();
    await expect(page.getByRole('heading', { name: 'التسويات', exact: true })).toBeVisible();
    await expect(page.getByLabel('نوع الطرف', { exact: true })).toBeEnabled();
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('AGENT');
    await selectId(page, 'الحساب', agentAccount.id);
    for (const s of settlements) {
      const v = await (
        await request.get('/api/v1/finance/settlements/' + s.id, { headers })
      ).json();
      await page.getByLabel('معالجة سجل ' + s.id, { exact: true }).check();
      await page.getByLabel('مبلغ دفع ' + s.id, { exact: true }).fill(String(v.netAmount));
    }
    await page.getByLabel('طريقة الدفع', { exact: true }).selectOption('CASH');
    await page.getByLabel('مرجع الدفع', { exact: true }).fill('UI-CASH-FULL');
    await page.getByRole('button', { name: 'إنشاء مسودة دفع للمختار', exact: true }).click();
    await expect(page.getByRole('status')).toContainText('مسودة الدفع');
    payments = (
      await (await request.get('/api/v1/finance/payments?pageSize=100', { headers })).json()
    ).items.filter(
      (p: { accountId: number; status: string }) =>
        p.accountId === agentAccount.id && p.status === 'DRAFT',
    );
    expect(payments).toHaveLength(1);
    await page.getByRole('link', { name: 'المدفوعات', exact: true }).first().click();
    await expect(page.getByRole('heading', { name: 'المدفوعات', exact: true })).toBeVisible();
    await expect(page.getByLabel('نوع الطرف', { exact: true })).toBeEnabled();
    await page.getByLabel('نوع الطرف', { exact: true }).selectOption('AGENT');
    await selectId(page, 'الحساب', agentAccount.id);
    await page.getByLabel('معالجة سجل ' + payments[0].id, { exact: true }).check();
    await actFinance('confirm');
    for (const s of settlements)
      expect(
        (await (await request.get('/api/v1/finance/settlements/' + s.id, { headers })).json())
          .status,
      ).toBe('PAID');
    await page.setViewportSize({ width: 390, height: 844 });
    await expect
      .poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
      .toBe(true);
    await capture(page, 'screenshots/payments-mobile.png');
    await page.getByRole('button', { name: 'تسجيل الخروج', exact: true }).click();
  } finally {
    await request
      .post('/api/v1/auth/logout', {
        headers,
        data: { refreshToken: tokens.refreshToken },
      })
      .catch(() => {});
  }
});


