import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { Geography } from '../pages/geography';
describe('Shared geography browsing', () => {
  let http: HttpTestingController;
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { snapshot: { data: { kind: 'areas' } } } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());
  it('keeps the searched filters while paging and provides no write controls', () => {
    const fixture = TestBed.createComponent(Geography);
    const component = fixture.componentInstance;
    http
      .expectOne('/api/v1/core/governorates?page=1&pageSize=100')
      .flush({
        items: [
          { governorateId: 5, code: '005', nameAr: 'القاهرة', nameEn: 'Cairo', isActive: true },
        ],
        totalCount: 1,
        page: 1,
        pageSize: 100,
      });
    http
      .expectOne((r) => r.url === '/api/v1/core/areas')
      .flush({ items: [], totalCount: 0, page: 1, pageSize: 20 });
    component.search = '001';
    component.governorate = '5';
    component.active = 'false';
    component.load(1);
    http
      .expectOne(
        (r) =>
          r.params.get('search') === '001' &&
          r.params.get('governorateId') === '5' &&
          r.params.get('isActive') === 'false',
      )
      .flush({
        items: [{ areaId: 1, governorateId: 5, code: '001', nameEn: 'Area', isActive: false }],
        totalCount: 21,
        page: 1,
        pageSize: 20,
      });
    component.search = 'changed without searching';
    component.load(2);
    http
      .expectOne((r) => r.params.get('page') === '2' && r.params.get('search') === '001')
      .flush({ items: [], totalCount: 21, page: 2, pageSize: 20 });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('input[type=file]')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('للعرض والتنزيل فقط');
    expect(fixture.nativeElement.textContent).not.toContain('حفظ');
    fixture.destroy();
  });
});
