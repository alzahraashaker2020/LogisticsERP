import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Pricing, pricePeriod, pricingUrl } from './pricing';
describe('Regional pricing invariants', () => {
  it('uploads an Excel file as multipart to the selected owner and downloads a binary template',()=>{
    TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting()]});const service=TestBed.inject(Pricing),http=TestBed.inject(HttpTestingController);const file=new File(['sheet'],'prices.xlsx');
    service.verify('merchants',91,file).subscribe();const upload=http.expectOne('/api/v1/pricing/merchants/91/excel/verify');expect(upload.request.body instanceof FormData).toBe(true);expect(upload.request.body.get('file')).toBe(file);expect(upload.request.headers.has('Content-Type')).toBe(false);upload.flush({token:'verified',rows:[]});
    service.template('couriers',0,true).subscribe();const template=http.expectOne('/api/v1/pricing/couriers/excel/template?empty=true');expect(template.request.responseType).toBe('blob');template.flush(new Blob(['sheet']));http.verify();
  });
  it('reuses the same verified token when retrying import and downloads errors as a workbook',()=>{
    TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting()]});const service=TestBed.inject(Pricing),http=TestBed.inject(HttpTestingController);
    for(let i=0;i<2;i++){service.importExcel('agents',12,'verified-owner-token').subscribe();const save=http.expectOne('/api/v1/pricing/agents/12/excel/import');expect(save.request.body).toEqual({token:'verified-owner-token'});save.flush({rows:[],errorsToken:null});}
    service.errorsExcel('agents',12,'errors-token').subscribe();const errors=http.expectOne('/api/v1/pricing/agents/12/excel/errors');expect(errors.request.body).toEqual({token:'errors-token'});expect(errors.request.responseType).toBe('blob');errors.flush(new Blob(['errors']));http.verify();
  });
  it('uses one company courier endpoint and separate merchant/agent owners', () => {
    expect(pricingUrl('couriers', 0)).toBe('/api/v1/pricing/couriers');
    expect(pricingUrl('couriers', 91)).toBe(pricingUrl('couriers', 12));
    expect(pricingUrl('merchants', 91)).toBe('/api/v1/pricing/merchants/91');
    expect(pricingUrl('agents', 12)).toBe('/api/v1/pricing/agents/12');
    expect(()=>pricingUrl('merchants', 0)).toThrow();
  });
  it('rejects invalid fees and backwards periods while retaining an explicit UTC offset', () => {
    expect(()=>pricePeriod('2026-10-20T10:00','2026-10-20T09:00',10)).toThrow();
    expect(()=>pricePeriod('2026-10-20T10:00','',-1)).toThrow();
    expect(()=>pricePeriod('2026-10-20T10:00','',1.001)).toThrow();
    expect(()=>pricePeriod('invalid','',10)).toThrow();
    expect(pricePeriod('2026-10-20T10:00','',10.5).effectiveFrom).toMatch(/Z$/);
    expect(pricePeriod('2026-10-20T10:00','',0).effectiveTo).toBeNull();
  });
  it('protects closing and coverage replacement with optimistic concurrency headers', () => {
    TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting()]});
    const service=TestBed.inject(Pricing), http=TestBed.inject(HttpTestingController);
    service.close('agents',12,{id:7,rowVersion:'0000000000000012'} as any,'2026-10-20T10:00:00Z').subscribe();
    const close=http.expectOne('/api/v1/pricing/agents/12/7/close');
    expect(close.request.headers.get('If-Match')).toBe('"0000000000000012"');close.flush({});
    service.saveCoverage('couriers',91,['2/*','3/8'],'"version"').subscribe();
    const coverage=http.expectOne('/api/v1/parties/couriers/91/coverage');
    expect(coverage.request.body.items).toEqual([{governorateId:2,areaId:null,isActive:true},{governorateId:3,areaId:8,isActive:true}]);
    expect(coverage.request.headers.get('If-Match')).toBe('"version"');coverage.flush({});http.verify();
  });
});
