import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute } from '@angular/router';
import { Auth } from './auth';
import { MasterDataPage } from '../pages/master-data';
const definition = {
  kind: 'branches',
  label: 'الفروع',
  readPermission: 'CORE_BRANCHES_READ',
  managePermission: 'CORE_BRANCHES_MANAGE',
  fields: [
    { key: 'code', label: 'الكود', type: 'text', maxLength: 30, required: true },
    { key: 'name', label: 'الاسم', type: 'text', maxLength: 200, required: true },
    { key: 'address', label: 'العنوان', type: 'text', maxLength: 500, required: false },
    { key: 'isActive', label: 'نشط', type: 'boolean', maxLength: 5, required: false },
  ],
};
describe('Master data safety', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { kind: 'branches' } } } },
        { provide: Auth, useValue: { has: () => true } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  function page() {
    const fixture = TestBed.createComponent(MasterDataPage);
    http
      .expectOne('/api/v1/master-data/branches')
      .flush({ definition, snapshot: { records: [], branches: [], coverage: [] } });
    return fixture;
  }
  it('freezes an uncertain manual write and retries its exact request id and payload', () => {
    const fixture = page();
    const component = fixture.componentInstance;
    component.draft = { code: '001', name: 'Branch', address: '', isActive: 'true' };
    component.save();
    const first = http.expectOne('/api/v1/master-data/branches/save');
    const body = first.request.body;
    expect(body.values.address).toBe('[مسح]');
    first.error(new ProgressEvent('network'));
    expect(component.locked()).toBe(true);
    const pending = component.pendingManual();
    component.draft['name'] = 'Changed after request';
    component.retryManual();
    const retry = http.expectOne('/api/v1/master-data/branches/save');
    expect(retry.request.body).toEqual(body);
    expect(retry.request.body.requestId).toBe(pending!.requestId);
    retry.flush({ row: 1, status: 'CREATED', id: 2 });
    http
      .expectOne('/api/v1/master-data/branches')
      .flush({ definition, snapshot: { records: [], branches: [], coverage: [] } });
    expect(component.pendingManual()).toBeNull();
    fixture.destroy();
  });
  it('preserves the verified import token after an unknown result', () => {
    const fixture = page();
    const component = fixture.componentInstance;
    component.preview.set({ token: 'same-plan', rows: [] });
    component.commit();
    const first = http.expectOne('/api/v1/master-data/branches/import');
    first.flush({ rows: [{ row: 2, status: 'UNKNOWN' }] });
    expect(component.unknownImport()).toBe(true);
    component.commit();
    const retry = http.expectOne('/api/v1/master-data/branches/import');
    expect(retry.request.body.token).toBe('same-plan');
    retry.flush({ rows: [{ row: 2, status: 'CREATED' }] });
    http
      .expectOne('/api/v1/master-data/branches')
      .flush({ definition, snapshot: { records: [], branches: [], coverage: [] } });
    expect(component.unknownImport()).toBe(false);
    fixture.destroy();
  });
  it('rejects oversized or non Excel uploads before contacting the server', () => {
    const fixture = page();
    const component = fixture.componentInstance;
    component.file = new File(['text'], 'wrong.csv');
    component.verify();
    expect(component.error()).toContain('.xlsx');
    http.expectNone('/api/v1/master-data/branches/verify');
    fixture.destroy();
  });
  it('keeps codes read only when editing and submits the current record version', () => {
    const fixture = page();
    const component = fixture.componentInstance;
    component.edit({
      id: 3,
      version: 'V',
      values: { code: '001', name: 'Name', address: 'Old', isActive: 'true' },
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('input[aria-label="الكود"]').readOnly).toBe(true);
    component.draft['name'] = 'Edited';
    component.save();
    const write = http.expectOne('/api/v1/master-data/branches/save');
    expect(write.request.body.id).toBe(3);
    expect(write.request.body.version).toBe('V');
    write.flush(
      { row: 1, status: 'ERROR', message: 'Stale' },
      { status: 409, statusText: 'Conflict' },
    );
    expect(component.pendingManual()).toBeNull();
    fixture.destroy();
  });
});
