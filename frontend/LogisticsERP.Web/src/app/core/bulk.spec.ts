import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { provideHttpClient } from '@angular/common/http';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { Auth } from './auth';
import { Operations } from './operations';
import { DeliveryApi } from './delivery';
import { CashApi } from './cash';
import { BulkOperations } from '../pages/bulk-operations';
import { ShipmentPicker, trackingNumbers } from '../shared/shipment-picker';
describe('Bulk workflows', () => {
  let ops: any, delivery: any, cash: any, mode: string;
  beforeEach(() => {
    mode = 'cash';
    ops = {
      find: vi.fn((tracking: string) =>
        of({
          shipment: {
            id: Number(tracking.slice(1)),
            trackingNo: tracking,
            status: 'DELIVERED',
            branchId: 1,
          },
          etag: '"0000000000000001"',
        }),
      ),
      all: vi.fn(() => of([])),
    };
    delivery = {
      attempts: vi.fn(() => of([{ id: 9, resultCode: 'DELIVERED' }])),
      assign: vi.fn(() => of(new HttpResponse({ body: { assignment: { capturedFee: 7 } } }))),
    };
    cash = {
      balance: vi.fn(() =>
        of({ orderAmount: 100, collectedAmount: 20, remainingAmount: 80, collections: [] }),
      ),
      charge: vi.fn(() => of({ outstandingAmount: 35, holderType: 'AGENT', finalizedAt: null })),
      collect: vi.fn(() => of({})),
      collectFee: vi.fn(() => of({})),
    };
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              data: {
                get mode() {
                  return mode;
                },
              },
            },
          },
        },
        { provide: Auth, useValue: { has: () => true, signedIn: () => true } },
        { provide: Operations, useValue: ops },
        { provide: DeliveryApi, useValue: delivery },
        { provide: CashApi, useValue: cash },
      ],
    });
  });
  it('deduplicates pasted tracking numbers', () =>
    expect(trackingNumbers('a1\nA1, b2; B2،c3')).toEqual(['A1', 'B2', 'C3']));
  it('preserves selected shipments when search pages change', () => {
    const picker = TestBed.createComponent(ShipmentPicker).componentInstance;
    picker.toggle({ id: 1, trackingNo: 'A1' } as never, true);
    picker.items.set([{ id: 2, trackingNo: 'A2' } as never]);
    picker.togglePage(true);
    expect([...picker.chosen().values()]).toEqual(['A1', 'A2']);
  });
  it('filters the complete result set by governorate, area and merchant', () => {
    const fixture = TestBed.createComponent(ShipmentPicker);
    fixture.componentRef.setInput('assignmentFilters', true);
    const picker = fixture.componentInstance;
    picker.governorateId = 1;
    picker.areaId = 10;
    picker.merchantId = 7;
    const rows = Array.from({ length: 26 }, (_, i) => ({
      id: i + 1,
      governorateId: i === 25 ? 1 : 2,
      areaId: 10,
      merchantId: 7,
    }));
    ops.all.mockImplementation((path: string) =>
      of(path.startsWith('/api/v1/shipments') ? rows : []),
    );
    picker.search();
    expect(picker.items().map((s) => s.id)).toEqual([26]);
    expect(picker.count()).toBe(1);
    expect(ops.all).toHaveBeenCalledWith(expect.stringContaining('merchantId=7'));
  });
  it('clears dropdown selection and search results when filters change', () => {
    const picker = TestBed.createComponent(ShipmentPicker).componentInstance;
    picker.toggle({ id: 1, trackingNo: 'T1' } as never, true);
    picker.items.set([{ id: 1 } as never]);
    picker.filtersChanged();
    expect(picker.chosen().size).toBe(0);
    expect(picker.items()).toHaveLength(0);
  });
  it('does not allow pasted tracking numbers to bypass assignment filters', async () => {
    const fixture = TestBed.createComponent(ShipmentPicker);
    fixture.componentRef.setInput('assignmentFilters', true);
    const picker = fixture.componentInstance;
    picker.governorateId = 1;
    ops.find.mockImplementation((tracking: string) =>
      of({ shipment: { trackingNo: tracking, governorateId: tracking === 'T1' ? 1 : 2 } }),
    );
    const emit = vi.spyOn(picker.add, 'emit');
    await (picker as any).filteredNumbers(['T1', 'T2']);
    expect(emit).toHaveBeenCalledWith(['T1']);
    expect(picker.numbers).toBe('T2');
    expect(picker.error()).toContain('T2');
  });
  it('continues assignment after a stale shipment, and never repeats accepted assignments', async () => {
    mode = 'assignment';
    const page = TestBed.createComponent(BulkOperations).componentInstance;
    ops.find.mockImplementation((tracking: string) =>
      of({
        shipment: {
          id: Number(tracking.slice(1)),
          trackingNo: tracking,
          status: 'SORTED',
          branchId: 1,
        },
        etag: '"0000000000000001"',
      }),
    );
    await page.add(['T1', 'T2']);
    page.partyId = 3;
    delivery.assign.mockImplementation((row: any) =>
      row.shipment.id === 1
        ? throwError(() => new HttpErrorResponse({ status: 412 }))
        : of(new HttpResponse({ body: { assignment: { capturedFee: 7 } } })),
    );
    await page.execute();
    expect(page.entries()[0].needsRead).toBe(true);
    expect(page.entries()[1].assignmentDone).toBe(true);
    expect(delivery.assign).toHaveBeenCalledTimes(2);
    await page.execute();
    expect(delivery.assign).toHaveBeenCalledTimes(2);
  });
  it('accepts valid collection rows while reporting an excessive amount in another', async () => {
    const page = TestBed.createComponent(BulkOperations).componentInstance;
    await page.add(['T1', 'T2']);
    page.entries()[0].goods = '81';
    page.entries()[1].goods = '50';
    await page.execute();
    expect(cash.collect).toHaveBeenCalledTimes(1);
    expect(page.entries()[0].needsRead).toBe(true);
    expect(page.entries()[1].goodsDone).toBe(true);
  });
  it('retains each uncertain request key and immutable amount while continuing other rows', async () => {
    const page = TestBed.createComponent(BulkOperations).componentInstance;
    await page.add(['T1', 'T2']);
    page.entries().forEach((e) => (e.goods = '50'));
    cash.collect.mockImplementationOnce(() =>
      throwError(() => new HttpErrorResponse({ status: 503 })),
    );
    await page.execute();
    const original = cash.collect.mock.calls[0][1];
    expect(page.entries()[0].pending?.requestId).toBe(original.requestId);
    expect(page.entries()[1].goodsDone).toBe(true);
    page.entries()[0].goods = '70';
    await page.resolve();
    expect(cash.collect.mock.calls[2][1]).toEqual(original);
    expect(page.entries()[0].pending).toBeUndefined();
    expect(page.entries()[0].goodsDone).toBe(true);
    await page.execute();
    expect(cash.collect).toHaveBeenCalledTimes(3);
  });
  it('refreshes the shipment version between goods and fee collections', async () => {
    const page = TestBed.createComponent(BulkOperations).componentInstance;
    await page.add(['T1']);
    page.entries()[0].goods = '50';
    page.entries()[0].fee = '20';
    ops.find.mockReturnValue(
      of({ shipment: { id: 1, status: 'DELIVERED' }, etag: '"0000000000000002"' }),
    );
    await page.execute();
    expect(cash.collect.mock.calls[0][0].etag).toBe('"0000000000000001"');
    expect(cash.collectFee.mock.calls[0][0].etag).toBe('"0000000000000002"');
  });
});
