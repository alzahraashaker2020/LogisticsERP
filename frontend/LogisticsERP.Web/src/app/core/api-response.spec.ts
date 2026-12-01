import {
  HttpErrorResponse,
  HttpResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HttpClient } from '@angular/common/http';
import { apiResponseInterceptor, unwrapApiResponse } from './api-response';
describe('API response contract', () => {
  it('unwraps view models including arrays and null', () => {
    expect(
      unwrapApiResponse({ viewModel: [{ id: 1 }], statusCode: 200, statusMessage: 'OK' }, 200),
    ).toEqual([{ id: 1 }]);
    expect(
      unwrapApiResponse({ viewModel: null, statusCode: 404, statusMessage: 'Not Found' }, 404),
    ).toBeNull();
  });
  it('rejects mismatched transport status', () =>
    expect(() =>
      unwrapApiResponse({ viewModel: {}, statusCode: 200, statusMessage: 'OK' }, 409),
    ).toThrow());
  it('preserves ETag and creation status for existing workflows', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiResponseInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    const client = TestBed.inject(HttpClient),
      http = TestBed.inject(HttpTestingController);
    let result: HttpResponse<unknown> | undefined;
    client
      .post('/api/v1/finance/settlements', {}, { observe: 'response' })
      .subscribe((r) => (result = r));
    http
      .expectOne('/api/v1/finance/settlements')
      .flush(
        { viewModel: { id: 9 }, statusCode: 201, statusMessage: 'Created' },
        { status: 201, statusText: 'Created', headers: { ETag: '"0000000000000001"' } },
      );
    expect(result?.body).toEqual({ id: 9 });
    expect(result?.status).toBe(201);
    expect(result?.headers.get('ETag')).toBe('"0000000000000001"');
    http.verify();
    TestBed.resetTestingModule();
  });
  it('preserves conflict errors for refresh and financial safeguards', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([apiResponseInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    const client = TestBed.inject(HttpClient),
      http = TestBed.inject(HttpTestingController);
    let result: HttpErrorResponse | undefined;
    client.patch('/api/v1/shipments/1/receive', {}).subscribe({ error: (e) => (result = e) });
    http
      .expectOne('/api/v1/shipments/1/receive')
      .flush(
        { viewModel: { title: 'Changed' }, statusCode: 412, statusMessage: 'Changed' },
        { status: 412, statusText: 'Precondition Failed' },
      );
    expect(result?.status).toBe(412);
    expect(result?.error.title).toBe('Changed');
    http.verify();
    TestBed.resetTestingModule();
  });
});
