import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { DeliveryApi, attemptBody, attemptValidation } from './delivery';
import { VersionedShipment } from './operations';
describe('Delivery safeguards', () => {
  it('requires receiver on successful delivery and notes on failure', () => {
    expect(attemptValidation('DELIVERED', '', '', '')).toBeTruthy();
    expect(attemptValidation('CUSTOMER_REFUSED', 'ignored', '', '')).toBeTruthy();
    expect(attemptValidation('DELIVERED', 'Recipient', '', '')).toBeNull();
  });
  it('rejects unknown outcomes and past rescheduling', () => {
    expect(attemptValidation('UNKNOWN', 'Recipient', 'notes', '')).toBeTruthy();
    expect(attemptValidation('RESCHEDULE', '', 'notes', '2020-01-01T10:00')).toBeTruthy();
  });
  it('clears obsolete receiver and schedule fields when result changes', () => {
    expect(attemptBody('CUSTOMER_REFUSED', 'Previous recipient', ' reason ', 'invalid')).toEqual({
      resultCode: 'CUSTOMER_REFUSED',
      receiverName: null,
      notes: 'reason',
      scheduledAt: null,
    });
  });
  it('sends the captured shipment version and never retries stale dispatch', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController),
      api = TestBed.inject(DeliveryApi);
    const row = { shipment: { id: 42 }, etag: '"0000000000000012"' } as VersionedShipment;
    let status = 0;
    api.dispatch(row).subscribe({ error: (e) => (status = e.status) });
    const req = http.expectOne('/api/v1/shipments/42/out-for-delivery');
    expect(req.request.method).toBe('PATCH');
    expect(req.request.headers.get('If-Match')).toBe(row.etag);
    req.flush({}, { status: 412, statusText: 'Precondition Failed' });
    expect(status).toBe(412);
    http.verify();
  });
  it('rejects writes without a valid captured version', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const api = TestBed.inject(DeliveryApi),
      http = TestBed.inject(HttpTestingController);
    let rejected = false;
    api
      .dispatch({ shipment: { id: 42 }, etag: '' } as VersionedShipment)
      .subscribe({ error: () => (rejected = true) });
    expect(rejected).toBe(true);
    http.expectNone('/api/v1/shipments/42/out-for-delivery');
    http.verify();
  });
});
