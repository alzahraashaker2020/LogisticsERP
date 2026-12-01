import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Operations, VersionedShipment } from './operations';
import { Shipment } from './models';
import { ShipmentWorkbench } from '../pages/shipment-workbench';
const row = (id: number): VersionedShipment => ({
  shipment: {
    id,
    trackingNo: `T-${id}`,
    customerName: 'Customer',
    customerMobile: '010',
    customerAddress: 'Address',
    orderAmount: 100,
    itemCount: 1,
    status: 'CREATED',
    location: 'MERCHANT',
    branchId: 1,
    merchantId: 1,
    createdAt: '2026-10-12T00:00:00Z',
  } as Shipment,
  etag: '"0000000000000001"',
});
describe('Shipment operations', () => {
  let http: HttpTestingController, ops: Operations;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { mode: 'receiving' } } } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    ops = TestBed.inject(Operations);
  });
  afterEach(() => http.verify());
  it('loads lookup pages beyond the first hundred', () => {
    let items: number[] = [];
    ops.all<number>('/lookup?isActive=true').subscribe((r) => (items = r));
    http.expectOne('/lookup?isActive=true&page=1&pageSize=100').flush({
      items: Array.from({ length: 100 }, (_, i) => i),
      page: 1,
      pageSize: 100,
      totalCount: 101,
    });
    http
      .expectOne('/lookup?isActive=true&page=2&pageSize=100')
      .flush({ items: [100], page: 2, pageSize: 100, totalCount: 101 });
    expect(items.length).toBe(101);
    expect(items[100]).toBe(100);
  });
  it('refuses a detail without its server version', () => {
    let rejected = false;
    ops.detail(1).subscribe({ error: () => (rejected = true) });
    http.expectOne('/api/v1/shipments/1').flush(row(1).shipment);
    expect(rejected).toBe(true);
  });
  it('sends the captured version with receipt without silently rereading it', () => {
    ops.receive(row(1), 7, ' note ').subscribe();
    const r = http.expectOne('/api/v1/shipments/1/receive');
    expect(r.request.headers.get('If-Match')).toBe(row(1).etag);
    expect(r.request.body).toEqual({ warehouseId: 7, notes: 'note' });
    r.flush(
      { ...row(1).shipment, status: 'RECEIVED_FROM_MERCHANT' },
      { headers: { ETag: '"0000000000000002"' } },
    );
    http.expectNone('/api/v1/shipments/1');
  });
  it('rejects an ambiguous search rather than choosing another customer shipment', () => {
    let rejected = false;
    ops.find('T-1').subscribe({ error: () => (rejected = true) });
    http
      .expectOne((r) => r.url === '/api/v1/shipments')
      .flush({ items: [row(2).shipment], totalCount: 1, page: 1, pageSize: 100 });
    expect(rejected).toBe(true);
    http.expectNone('/api/v1/shipments/2');
  });
  it('continues receipt after a rejection and keeps individual outcomes', () => {
    const fixture = TestBed.createComponent(ShipmentWorkbench);
    http
      .expectOne('/api/v1/core/warehouses?isActive=true&page=1&pageSize=100')
      .flush({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    const c = fixture.componentInstance;
    c.warehouse = 7;
    c.rows.set([1, 2, 3].map((id) => ({ ...row(id), result: 'pending', message: '' })));
    c.submit();
    http
      .expectOne('/api/v1/shipments/1/receive')
      .flush(
        { ...row(1).shipment, status: 'RECEIVED_FROM_MERCHANT' },
        { headers: { ETag: '"0000000000000002"' } },
      );
    http
      .expectOne('/api/v1/shipments/2/receive')
      .flush({}, { status: 412, statusText: 'Precondition Failed' });
    http
      .expectOne('/api/v1/shipments/3/receive')
      .flush(
        { ...row(3).shipment, status: 'RECEIVED_FROM_MERCHANT' },
        { headers: { ETag: '"0000000000000002"' } },
      );
    expect(c.count('accepted')).toBe(2);
    expect(c.count('rejected')).toBe(1);
    expect(c.rows()[1].shipment.status).toBe('CREATED');
    expect(c.busy()).toBe(false);
  });
  it('reports partial sorting without changing rejected shipment status', () => {
    const fixture = TestBed.createComponent(ShipmentWorkbench);
    http
      .expectOne('/api/v1/core/warehouses?isActive=true&page=1&pageSize=100')
      .flush({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    const c = fixture.componentInstance;
    c.sorting = true;
    c.warehouse = 7;
    c.rows.set([1, 2].map((id) => ({ ...row(id), result: 'pending', message: '' })));
    c.submit();
    const r = http.expectOne('/api/v1/sorting/batches');
    expect(r.request.body.items[1].eTag).toBe(row(2).etag);
    r.flush({
      batch: { id: 1, batchNo: 'SORT-1' },
      acceptedShipmentIds: [1],
      rejected: [{ shipmentId: 2, reason: 'STALE_VERSION', outcome: 'NOT_SORTED' }],
      acceptedCount: 1,
      rejectedCount: 1,
    });
    expect(c.rows()[0].shipment.status).toBe('SORTED');
    expect(c.rows()[1].shipment.status).toBe('CREATED');
    expect(c.count('accepted')).toBe(1);
    expect(c.count('rejected')).toBe(1);
  });
  it('treats a receipt response without confirmation metadata as uncertain', () => {
    const fixture = TestBed.createComponent(ShipmentWorkbench);
    http
      .expectOne('/api/v1/core/warehouses?isActive=true&page=1&pageSize=100')
      .flush({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    const c = fixture.componentInstance;
    c.warehouse = 7;
    c.rows.set([{ ...row(1), result: 'pending', message: '' }]);
    c.submit();
    http.expectOne('/api/v1/shipments/1/receive').flush(row(1).shipment);
    expect(c.count('uncertain')).toBe(1);
    expect(c.count('rejected')).toBe(0);
  });
  it('marks a transport failure as uncertain rather than asserting rejection', () => {
    const fixture = TestBed.createComponent(ShipmentWorkbench);
    http
      .expectOne('/api/v1/core/warehouses?isActive=true&page=1&pageSize=100')
      .flush({ items: [], page: 1, pageSize: 100, totalCount: 0 });
    const c = fixture.componentInstance;
    c.warehouse = 7;
    c.rows.set([{ ...row(1), result: 'pending', message: '' }]);
    c.submit();
    http.expectOne('/api/v1/shipments/1/receive').error(new ProgressEvent('network'));
    expect(c.count('uncertain')).toBe(1);
    expect(c.pending().length).toBe(0);
  });
});
