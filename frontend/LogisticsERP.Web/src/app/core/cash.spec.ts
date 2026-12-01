import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Auth } from './auth';
import { CashApi, CashLine, lineValidation, moneyCents } from './cash';
import { VersionedShipment } from './operations';
import { CashCollections } from '../pages/cash-collections';
import { CashHandovers } from '../pages/cash-handovers';
const row = {
  shipment: { id: 42, status: 'DELIVERED', branchId: 1, trackingNo: 'T42' },
  etag: '"0000000000000012"',
} as VersionedShipment;
const line = (id = 1): CashLine => ({
  key: 'GOODS-' + id,
  kind: 'GOODS',
  id,
  tracking: 'T42',
  branchId: 1,
  holderType: 'COURIER',
  holderId: 3,
  available: 80,
  amount: '30.25',
  selected: true,
});
describe('Cash amount and allocation validation', () => {
  it('represents amounts in exact cents', () => {
    expect(moneyCents('0.01')).toBe(1);
    expect(moneyCents(' 30.25 ')).toBe(3025);
    expect(moneyCents('80')).toBe(8000);
  });
  it('rejects zero, negative, nonfinite, scientific and excessive precision', () => {
    for (const value of ['0', '-1', 'NaN', 'Infinity', '1e3', '1.001', '1,000', ''])
      expect(moneyCents(value)).toBeNull();
  });
  it('allows partial allocation from goods and fees for the same holder', () => {
    expect(lineValidation([line(), { ...line(2), key: 'FEE-2', kind: 'FEE' }])).toBeNull();
  });
  it('rejects allocation above the available amount', () => {
    expect(lineValidation([{ ...line(), amount: '80.01' }])).toBeTruthy();
  });
  it('rejects mixed branches', () => {
    expect(lineValidation([line(), { ...line(2), branchId: 2 }])).toContain('نفس الفرع');
  });
  it('rejects mixed couriers or an agent with the same numeric ID', () => {
    expect(lineValidation([line(), { ...line(2), holderId: 4 }])).toBeTruthy();
    expect(lineValidation([line(), { ...line(2), holderType: 'AGENT' }])).toBeTruthy();
  });
  it('rejects duplicated and empty selections', () => {
    expect(lineValidation([line(), line()])).toBeTruthy();
    expect(lineValidation([{ ...line(), selected: false }])).toBeTruthy();
  });
});
describe('Cash HTTP and uncertain outcomes', () => {
  let http: HttpTestingController, api: CashApi, permissions: Set<string>;
  beforeEach(() => {
    permissions = new Set(['OPS_COLLECTIONS_READ', 'OPS_COLLECTIONS_CREATE', 'OPS_DELIVERY_READ']);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: { get: () => null } } } },
        {
          provide: Auth,
          useValue: { has: (p: string) => permissions.has(p), signedIn: () => true },
        },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(CashApi);
  });
  afterEach(() => {
    // Action discovery is a separate feature; these tests exercise cash request safety.
    http.match('/api/v1/workbook-actions').forEach(request=>request.flush([]));
    http.verify();
  });
  it('retains the creation key when a committed response is missing its version', () => {
    permissions.add('OPS_CASH_HANDOVERS_CREATE');
    const page = TestBed.createComponent(CashHandovers).componentInstance;
    page.lines.set([line()]);
    page.create();
    const first = http.expectOne('/api/v1/cash-handovers'),
      body = first.request.body;
    first.flush({ handover: { id: 5 }, lines: [], shippingFeeLines: [] });
    expect(page.pending()?.requestId).toBe(body.requestId);
    page.retryCreate();
    const retry = http.expectOne('/api/v1/cash-handovers');
    expect(retry.request.body).toEqual(body);
    retry.flush({}, { status: 503, statusText: 'Unknown' });
  });
  it('sends the captured shipment version and excludes client-only context', () => {
    api
      .collect(row, { amount: 80, deliveryAttemptId: 9, requestId: 'key', referenceNo: null })
      .subscribe();
    const req = http.expectOne('/api/v1/shipments/42/collections');
    expect(req.request.headers.get('If-Match')).toBe(row.etag);
    expect(req.request.body).toEqual({
      amount: 80,
      deliveryAttemptId: 9,
      requestId: 'key',
      referenceNo: null,
    });
    req.flush({});
  });
  it('uses the handover version for confirmation, separate from shipment version', () => {
    const tag = '"0000000000000099"';
    api.transition(5, tag, 'confirm', 80).subscribe();
    const req = http.expectOne('/api/v1/cash-handovers/5/confirm');
    expect(req.request.headers.get('If-Match')).toBe(tag);
    expect(req.request.body).toEqual({ amount: 80 });
    req.flush(
      { handover: { id: 5 }, lines: [], shippingFeeLines: [] },
      { headers: { ETag: '"0000000000000100"' } },
    );
  });
  it('rejects missing resource versions', () => {
    expect(() => api.transition(5, '', 'submit')).toThrow();
  });
  it('blocks stale collection and never retries it automatically', () => {
    const page = TestBed.createComponent(CashCollections).componentInstance;
    page.current.set(row);
    page.balance.set({
      orderAmount: 200,
      collectedAmount: 0,
      remainingAmount: 200,
      collections: [],
    });
    page.attempts.set([{ id: 9, resultCode: 'DELIVERED' } as never]);
    page.goodsAmount = '80';
    page.collect('GOODS');
    http
      .expectOne('/api/v1/shipments/42/collections')
      .flush({}, { status: 412, statusText: 'Stale' });
    expect(page.blocked()).toBe(true);
    expect(page.pending()).toBeNull();
    page.collect('GOODS');
    http.expectNone('/api/v1/shipments/42/collections');
  });
  it('retains the exact request and amount after an uncertain response', () => {
    const page = TestBed.createComponent(CashCollections).componentInstance;
    page.current.set(row);
    page.balance.set({
      orderAmount: 200,
      collectedAmount: 0,
      remainingAmount: 200,
      collections: [],
    });
    page.attempts.set([{ id: 9, resultCode: 'DELIVERED' } as never]);
    page.goodsAmount = '80';
    page.collect('GOODS');
    const first = http.expectOne('/api/v1/shipments/42/collections');
    const body = first.request.body;
    first.flush({}, { status: 503, statusText: 'Unknown' });
    expect(page.canLeave()).toBe(false);
    page.goodsAmount = '150';
    page.retry();
    const retry = http.expectOne('/api/v1/shipments/42/collections');
    expect(retry.request.body).toEqual(body);
    expect(retry.request.headers.get('If-Match')).toBe(row.etag);
    retry.flush({}, { status: 503, statusText: 'Unknown' });
  });
  it('does not collect without the action permission', () => {
    permissions.delete('OPS_COLLECTIONS_CREATE');
    const page = TestBed.createComponent(CashCollections).componentInstance;
    page.current.set(row);
    page.goodsAmount = '80';
    page.collect('GOODS');
    http.expectNone('/api/v1/shipments/42/collections');
  });
  it('rejects a mismatching cash receipt before sending confirmation', () => {
    permissions.add('OPS_CASH_HANDOVERS_CONFIRM');
    const page = TestBed.createComponent(CashHandovers).componentInstance;
    page.selected.set({
      details: {
        handover: { id: 5, status: 'SUBMITTED', expectedAmount: 80 } as never,
        lines: [],
        shippingFeeLines: [],
      },
      etag: '"0000000000000099"',
    });
    page.received = '79.99';
    page.transition('confirm');
    expect(page.error()).toContain('يطابق');
    http.expectNone('/api/v1/cash-handovers/5/confirm');
  });
  it('retains the exact handover payload after uncertain creation', () => {
    permissions.add('OPS_CASH_HANDOVERS_CREATE');
    const page = TestBed.createComponent(CashHandovers).componentInstance;
    page.lines.set([line()]);
    page.create();
    const first = http.expectOne('/api/v1/cash-handovers');
    const body = first.request.body;
    first.flush({}, { status: 503, statusText: 'Unknown' });
    page.lines()[0].amount = '70';
    page.retryCreate();
    const retry = http.expectOne('/api/v1/cash-handovers');
    expect(retry.request.body).toEqual(body);
    expect(retry.request.body.lines[0].amount).toBe(30.25);
    retry.flush({}, { status: 503, statusText: 'Unknown' });
  });
});

