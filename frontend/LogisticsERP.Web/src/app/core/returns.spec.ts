import { TestBed } from '@angular/core/testing';
import {
  HttpClient,
  HttpErrorResponse,
  HttpResponse,
  provideHttpClient,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ReturnsApi, eligibleReturn, ReturnRecord, returnPermission, returnUtc } from './returns';
import { Operations, VersionedShipment } from './operations';
import { CashApi } from './cash';
import { Auth } from './auth';
import { ReturnsWorkflow } from '../pages/returns-workflow';
const row = (id = 1, status = 'CUSTOMER_REFUSED', location = 'COURIER'): VersionedShipment => ({
  shipment: { id, trackingNo: 'T' + id, merchantId: 7, branchId: 1, status, location } as never,
  etag: '"0000000000000001"',
});
const record = (status: string): ReturnRecord => ({
  id: 99,
  shipmentId: 1,
  status,
  reasonCode: 'OTHER',
  requestedAt: '2026-10-12T00:00:00Z',
});
describe('Return transitions', () => {
  it('interprets unzoned SQL timestamps as UTC and preserves existing offsets', () => {
    expect(returnUtc('2026-10-12T10:00:00')).toBe('2026-10-12T10:00:00Z');
    expect(returnUtc('2026-10-12T10:00:00+00:00')).toBe('2026-10-12T10:00:00+00:00');
    expect(returnUtc(null)).toBeNull();
  });
  it('separates undelivered and post-delivery return requests', () => {
    expect(eligibleReturn('normal', 'REQUEST', row(), undefined)).toBe(true);
    expect(eligibleReturn('normal', 'REQUEST', row(1, 'DELIVERED', 'CUSTOMER'), undefined)).toBe(
      false,
    );
    expect(eligibleReturn('post', 'REQUEST', row(1, 'DELIVERED', 'CUSTOMER'), undefined)).toBe(
      true,
    );
  });
  it('does not hand goods to merchant before warehouse receipt', () => {
    expect(
      eligibleReturn('normal', 'COMPLETE', row(1, 'RETURN_IN_PROGRESS'), record('IN_PROGRESS')),
    ).toBe(false);
    expect(
      eligibleReturn(
        'normal',
        'COMPLETE',
        row(1, 'RETURNED_TO_WAREHOUSE', 'WAREHOUSE'),
        record('IN_PROGRESS'),
      ),
    ).toBe(true);
  });
  it('allows cancellation only before physical pickup', () => {
    expect(
      eligibleReturn(
        'post',
        'CANCEL_PICKUP',
        row(1, 'DELIVERED', 'CUSTOMER'),
        record('PICKUP_ASSIGNED'),
      ),
    ).toBe(true);
    expect(
      eligibleReturn('post', 'CANCEL', row(1, 'RETURN_IN_PROGRESS', 'AGENT'), record('PICKED_UP')),
    ).toBe(false);
  });
  it('requires completed physical return before refund and forbids closed refunds', () => {
    expect(
      eligibleReturn(
        'post',
        'REFUND',
        row(1, 'RETURNED_TO_WAREHOUSE', 'WAREHOUSE'),
        record('AT_WAREHOUSE'),
      ),
    ).toBe(false);
    expect(
      eligibleReturn(
        'post',
        'REFUND',
        row(1, 'RETURNED_TO_MERCHANT', 'RETURNED_TO_MERCHANT'),
        record('RETURNED_TO_MERCHANT'),
      ),
    ).toBe(true);
    expect(
      eligibleReturn(
        'post',
        'REFUND',
        row(1, 'RETURNED_TO_MERCHANT', 'RETURNED_TO_MERCHANT'),
        record('CLOSED'),
      ),
    ).toBe(false);
  });
  it('uses action permissions and the financial refund permission', () => {
    expect(returnPermission('normal', 'REJECT')).toBe('OPS_RETURNS_REVIEW');
    expect(returnPermission('post', 'CANCEL_PICKUP')).toBe('OPS_POST_RETURNS_CANCEL_PICKUP');
    expect(returnPermission('post', 'REFUND')).toBe('FIN_CUSTOMER_REFUNDS_CREATE');
  });
});
describe('Return API versions', () => {
  let api: ReturnsApi, http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    api = TestBed.inject(ReturnsApi);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  it('sends the captured shipment version on ordinary return actions', () => {
    api.mutate('normal', row(), 'APPROVE', 99, { notes: 'review' }).subscribe();
    const req = http.expectOne('/api/v1/shipments/1/returns/99/approve');
    expect(req.request.method).toBe('PATCH');
    expect(req.request.headers.get('If-Match')).toBe(row().etag);
    req.flush({});
  });
  it('sends refund evidence and the unchanged request key', () => {
    const body = { amount: 50, method: 'BANK_TRANSFER', reference: 'BANK-1', requestId: 'key' };
    api.mutate('post', row(), 'REFUND', 99, body).subscribe();
    const req = http.expectOne('/api/v1/shipments/1/post-delivery-returns/99/refund');
    expect(req.request.body).toEqual(body);
    expect(req.request.headers.get('If-Match')).toBe(row().etag);
    req.flush({});
  });
});
describe('Bulk return safeguards', () => {
  let ops: any, api: any, cash: any, permission: any, committed: Set<number>, post: boolean;
  beforeEach(() => {
    committed = new Set();
    post = false;
    ops = {
      all: vi.fn(() => of([])),
      find: vi.fn((t: string) => {
        const id = Number(t.slice(1));
        return of(
          row(
            id,
            post
              ? 'RETURNED_TO_MERCHANT'
              : committed.has(id)
                ? 'RETURN_REQUESTED'
                : id === 1
                  ? 'CUSTOMER_REFUSED'
                  : 'CREATED',
            post ? 'RETURNED_TO_MERCHANT' : 'COURIER',
          ),
        );
      }),
    };
    api = {
      read: vi.fn((_kind: string, id: number) =>
        of(
          post
            ? [{ ...record(committed.has(id) ? 'CLOSED' : 'RETURNED_TO_MERCHANT'), shipmentId: id }]
            : committed.has(id)
              ? [{ ...record('REQUESTED'), shipmentId: id }]
              : [],
        ),
      ),
      mutate: vi.fn((_kind: string, r: VersionedShipment) => {
        committed.add(r.shipment.id);
        return of(new HttpResponse({ body: {} }));
      }),
    };
    cash = {
      balance: vi.fn(() =>
        of({ orderAmount: 100, collectedAmount: 50, remainingAmount: 50, collections: [] }),
      ),
    };
    permission = vi.fn(() => true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: { get: () => null } } } },
        { provide: Auth, useValue: { has: permission, signedIn: () => true } },
        { provide: Operations, useValue: ops },
        { provide: ReturnsApi, useValue: api },
        { provide: CashApi, useValue: cash },
        { provide: HttpClient, useValue: { get: () => of([]) } },
      ],
    });
  });
  it('accepts eligible rows while reporting an ineligible row', async () => {
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    await page.add(['T1', 'T2']);
    page.notes = 'سبب الرجوع';
    await page.execute();
    expect(api.mutate).toHaveBeenCalledTimes(1);
    expect(page.message()).toContain('1 شحنة ناجحة، 1 شحنة تحتاج مراجعة');
    await page.execute();
    expect(api.mutate).toHaveBeenCalledTimes(1);
  });
  it('blocks a stale row until reread, without retrying the mutation', async () => {
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    await page.add(['T1']);
    page.notes = 'سبب الرجوع';
    api.mutate.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 412 })));
    await page.execute();
    expect(page.entries()[0].needsRead).toBe(true);
    await page.execute();
    expect(api.mutate).toHaveBeenCalledTimes(1);
  });
  it('prevents merchant handover to a different merchant', async () => {
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    const e = {
      tracking: 'T1',
      row: row(1, 'RETURNED_TO_WAREHOUSE', 'WAREHOUSE'),
      records: [record('IN_PROGRESS')],
      balance: null,
      selected: true,
      needsRead: false,
      outcome: '',
      note: '',
      refundAmount: '',
      reference: '',
    };
    page.entries.set([e]);
    page.action = 'COMPLETE';
    page.merchantId = 8;
    await page.execute();
    expect(api.mutate).not.toHaveBeenCalled();
    expect(e.note).toContain('التاجر المختار');
  });
  it('refunds actual collections rather than full order price', async () => {
    post = true;
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    page.kind = 'post';
    await page.add(['T1']);
    page.action = 'REFUND';
    page.entries()[0].refundAmount = '100';
    page.entries()[0].reference = 'receipt';
    await page.execute();
    expect(api.mutate).not.toHaveBeenCalled();
    expect(page.entries()[0].note).toContain('المحصل فعليًا');
  });
  it('retains the original refund amount, evidence and key after an uncertain reply', async () => {
    post = true;
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    page.kind = 'post';
    await page.add(['T1']);
    page.action = 'REFUND';
    page.entries()[0].refundAmount = '50';
    page.entries()[0].reference = 'receipt';
    api.mutate.mockImplementationOnce(() =>
      throwError(() => new HttpErrorResponse({ status: 503 })),
    );
    await page.execute();
    const original = api.mutate.mock.calls[0][4];
    expect(page.canLeave()).toBe(false);
    page.entries()[0].refundAmount = '99';
    page.entries()[0].reference = 'changed';
    await page.resolveRefunds();
    expect(api.mutate.mock.calls[1][4]).toEqual(original);
    expect(page.entries()[0].pending).toBeUndefined();
    await page.execute();
    expect(api.mutate).toHaveBeenCalledTimes(2);
  });
  it('never performs an action without its permission', async () => {
    const page = TestBed.createComponent(ReturnsWorkflow).componentInstance;
    await page.add(['T1']);
    permission.mockImplementation((p: string) => p !== 'OPS_RETURNS_REQUEST');
    page.notes = 'سبب الرجوع';
    await page.execute();
    expect(api.mutate).not.toHaveBeenCalled();
  });
});
