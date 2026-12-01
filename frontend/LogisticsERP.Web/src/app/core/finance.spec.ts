import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute } from '@angular/router';
import { vi } from 'vitest';
import {
  FinanceApi,
  FinanceRecord,
  financeEligible,
  paymentAvailable,
  paymentLines,
} from './finance';
import { FinanceWorkflow } from '../pages/finance-workflow';
import { Auth } from './auth';
import { Operations } from './operations';
const settlement = (extra: Partial<FinanceRecord> = {}): FinanceRecord => ({
  id: 1,
  accountId: 7,
  number: 'S1',
  status: 'APPROVED',
  netAmount: 100,
  unpaidAmount: 80,
  reservedPaymentAmount: 20,
  ...extra,
});
describe('Finance balances and transitions', () => {
  it('subtracts reservations and uses cents', () =>
    expect(paymentAvailable(settlement())).toBe(6000));
  it('accepts partial allocations and several settlements for one account', () =>
    expect(
      paymentLines(
        [
          { record: settlement(), amount: '30.25' },
          { record: settlement({ id: 2 }), amount: '60' },
        ],
        7,
      ),
    ).toEqual([
      { settlementId: 1, amount: 30.25 },
      { settlementId: 2, amount: 60 },
    ]));
  it('rejects exceeding unreserved balance', () =>
    expect(() => paymentLines([{ record: settlement(), amount: '60.01' }], 7)).toThrow());
  it('rejects mixed account allocations', () =>
    expect(() =>
      paymentLines([{ record: settlement({ accountId: 8 }), amount: '10' }], 7),
    ).toThrow());
  it('rejects duplicate settlements and fractional cents', () => {
    expect(() =>
      paymentLines(
        [
          { record: settlement(), amount: '10' },
          { record: settlement(), amount: '10' },
        ],
        7,
      ),
    ).toThrow();
    expect(() => paymentLines([{ record: settlement(), amount: '1.001' }], 7)).toThrow();
  });
  it('does not pay drafts or paid records', () => {
    for (const status of ['DRAFT', 'PAID', 'CLOSED'])
      expect(() => paymentLines([{ record: settlement({ status }), amount: '10' }], 7)).toThrow();
  });
  it('requires draft approval and prevents cancelling reserved or paid settlements', () => {
    expect(financeEligible('settlements', 'approve', settlement({ status: 'DRAFT' }))).toBe(true);
    expect(financeEligible('settlements', 'cancel', settlement())).toBe(false);
    expect(
      financeEligible(
        'settlements',
        'cancel',
        settlement({ reservedPaymentAmount: 0, paidAmount: 1 }),
      ),
    ).toBe(false);
  });
  it('only reverses original confirmed payments', () => {
    expect(financeEligible('payments', 'reverse', settlement({ status: 'CONFIRMED' }))).toBe(true);
    expect(
      financeEligible(
        'payments',
        'reverse',
        settlement({ status: 'CONFIRMED', reversalOfPaymentId: 99 }),
      ),
    ).toBe(false);
    expect(financeEligible('payments', 'confirm', settlement({ status: 'REVERSED' }))).toBe(false);
  });
});
describe('Finance version and uncertain request handling', () => {
  afterEach(() => TestBed.resetTestingModule());
  it('requires the actual version and sends If-Match with transitions', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(FinanceApi),
      http = TestBed.inject(HttpTestingController);
    const read = api.read('settlements', 1);
    http
      .expectOne('/api/v1/finance/settlements/1')
      .flush(settlement(), { headers: { ETag: '"0000000000000001"' } });
    const v = await read;
    const changed = api.transition('settlements', v, 'approve', 'Checked');
    const req = http.expectOne('/api/v1/finance/settlements/1/approve');
    expect(req.request.headers.get('If-Match')).toBe(v.etag);
    req.flush(settlement());
    await changed;
    http.verify();
  });
  function page(api: any, permissions = true) {
    TestBed.configureTestingModule({
      providers: [
        { provide: FinanceApi, useValue: api },
        { provide: Operations, useValue: {} },
        { provide: Auth, useValue: { has: () => permissions } },
        { provide: ActivatedRoute, useValue: { snapshot: { data: { kind: 'settlements' } } } },
      ],
    });
    vi.spyOn(FinanceWorkflow.prototype, 'init').mockResolvedValue();
    return TestBed.runInInjectionContext(() => new FinanceWorkflow());
  }
  it('retains immutable payment body after an unknown result and resolves same request', async () => {
    const api = {
      create: vi
        .fn()
        .mockRejectedValueOnce(new HttpErrorResponse({ status: 503 }))
        .mockResolvedValue({ id: 9 }),
      all: vi.fn().mockResolvedValue([]),
      account: vi.fn().mockResolvedValue({ id: 7 }),
    };
    const c = page(api);
    c.accountId = 7;
    c.reference = 'Bank';
    c.entries.set([
      {
        value: { record: settlement(), etag: '"0000000000000001"' },
        selected: true,
        amount: '10',
        message: '',
      },
    ]);
    await c.createPayment();
    expect(c.pending()).toHaveLength(1);
    expect(c.canLeave()).toBe(false);
    const body = api.create.mock.calls[0][1];
    c.reference = 'Other';
    await c.resolve();
    expect(api.create.mock.calls[1][1]).toBe(body);
    expect(body.reference).toBe('Bank');
    expect(c.pending()).toHaveLength(0);
    vi.restoreAllMocks();
  });
  it('accepts valid payment rows while identifying invalid ones', async () => {
    const api = {
      create: vi.fn().mockResolvedValue({ id: 9 }),
      all: vi.fn().mockResolvedValue([]),
    };
    const c = page(api);
    c.accountId = 7;
    c.reference = 'Cash';
    c.entries.set([
      {
        value: { record: settlement(), etag: '"0000000000000001"' },
        selected: true,
        amount: '10',
        message: '',
      },
      {
        value: { record: settlement({ id: 2, status: 'DRAFT' }), etag: '"0000000000000002"' },
        selected: true,
        amount: '10',
        message: '',
      },
    ]);
    await c.createPayment();
    expect(api.create.mock.calls[0][1].lines).toEqual([{ settlementId: 1, amount: 10 }]);
    vi.restoreAllMocks();
  });
  it('does not write without permission', async () => {
    const api = { create: vi.fn(), all: vi.fn() };
    const c = page(api, false);
    await c.createPayment();
    await c.createSettlements();
    expect(api.create).not.toHaveBeenCalled();
    vi.restoreAllMocks();
  });
  it('stale financial transition stops that row until reread and continues others', async () => {
    const api = {
      transition: vi
        .fn()
        .mockRejectedValueOnce(new HttpErrorResponse({ status: 412 }))
        .mockResolvedValue({}),
      read: vi
        .fn()
        .mockResolvedValue({ record: settlement({ id: 2 }), etag: '"0000000000000003"' }),
    };
    const c = page(api);
    c.action = 'approve';
    c.reason = 'Checked';
    c.entries.set(
      [1, 2].map((id) => ({
        value: { record: settlement({ id, status: 'DRAFT' }), etag: '"0000000000000001"' },
        selected: true,
        amount: '',
        message: '',
      })),
    );
    await c.transition();
    expect(api.transition).toHaveBeenCalledTimes(2);
    expect(c.entries()[0].needsRead).toBe(true);
    expect(c.entries()[1].selected).toBe(false);
    await c.transition();
    expect(api.transition).toHaveBeenCalledTimes(2);
    vi.restoreAllMocks();
  });
});
